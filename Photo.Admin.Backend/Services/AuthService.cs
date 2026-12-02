using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using Photo.Admin.Backend.DTOs;
using Photo.Admin.Backend.Exceptions;
using Photo.Admin.Backend.Interface;
using Photo.Admin.Backend.Models;

namespace Photo.Admin.Backend.Services
{
    public class AuthService : IAuthService
    {
        private readonly MongoDbContext _db;
        private readonly IJwtService _jwt;
        private readonly IEmailSender _email;
        private readonly AppOptions _app;
        private readonly ILogger<AuthService> _logger;

        public AuthService(MongoDbContext db, IJwtService jwt, IEmailSender email, IOptions<AppOptions> app, ILogger<AuthService> logger)
        {
            _db = db;
            _jwt = jwt;
            _email = email;
            _app = app.Value;
            _logger = logger;
        }

        public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
        {
            var email = Guard.NormalizeEmail(request.Email);
            var user = await _db.Users.Find(x => x.Email == email).FirstOrDefaultAsync(ct);

            // Same message for unknown email and wrong password to avoid account enumeration.
            if (user == null || !VerifyPassword(request.Password, user.PasswordHash))
                throw new UnauthorizedException("Invalid email or password.");

            if (!user.IsActive)
                throw new ForbiddenException("Your account is deactivated. Please contact support.");

            await _db.Users.UpdateOneAsync(x => x.Id == user.Id,
                Builders<User>.Update.Set(x => x.LastLoginAt, DateTime.UtcNow), cancellationToken: ct);

            return await BuildAuthResponseAsync(user, ct);
        }

        public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
        {
            var email = Guard.NormalizeEmail(request.Email);
            if (await _db.Users.Find(x => x.Email == email).AnyAsync(ct))
                throw new ConflictException("An account with this email already exists.");

            var now = DateTime.UtcNow;
            var user = new User
            {
                FullName = request.FullName.Trim(),
                Age = request.Age,
                Gender = request.Gender,
                Address = request.Address.Trim(),
                Country = request.Country.Trim(),
                State = request.State.Trim(),
                Pincode = request.Pincode.Trim(),
                PhotographyClub = string.IsNullOrWhiteSpace(request.PhotographyClub) ? null : request.PhotographyClub.Trim(),
                IsdCode = request.IsdCode.Trim(),
                MobileNumber = request.MobileNumber.Trim(),
                Email = email,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
                Role = UserRoles.User,
                AcceptedTerms = true,
                TermsAcceptedAt = now,
                CreatedAt = now,
                LastLoginAt = now
            };

            try
            {
                await _db.Users.InsertOneAsync(user, cancellationToken: ct);
            }
            catch (MongoWriteException ex) when (ex.WriteError?.Category == ServerErrorCategory.DuplicateKey)
            {
                throw new ConflictException("An account with this email already exists.");
            }

            _logger.LogInformation("New participant registered: {UserId}", user.Id);
            return await BuildAuthResponseAsync(user, ct);
        }

        public async Task ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken ct = default)
        {
            var email = Guard.NormalizeEmail(request.Email);
            var user = await _db.Users.Find(x => x.Email == email && x.IsActive).FirstOrDefaultAsync(ct);

            // Always behave the same way whether or not the account exists.
            if (user == null) return;

            var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
                .Replace('+', '-').Replace('/', '_').TrimEnd('=');

            await _db.Users.UpdateOneAsync(x => x.Id == user.Id,
                Builders<User>.Update
                    .Set(x => x.PasswordResetTokenHash, Guard.Sha256(token))
                    .Set(x => x.PasswordResetExpiresAt, DateTime.UtcNow.AddMinutes(_app.PasswordResetTokenMinutes)),
                cancellationToken: ct);

            var link = $"{_app.PasswordResetUrl}?token={Uri.EscapeDataString(token)}";
            await _email.SendPasswordResetAsync(user.Email, user.FullName, link, ct);
        }

        public async Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default)
        {
            var hash = Guard.Sha256(request.Token.Trim());
            var now = DateTime.UtcNow;
            var user = await _db.Users
                .Find(x => x.PasswordResetTokenHash == hash && x.PasswordResetExpiresAt > now && x.IsActive)
                .FirstOrDefaultAsync(ct);

            if (user == null)
                throw new BadRequestException("This password reset link is invalid or has expired.");

            await _db.Users.UpdateOneAsync(x => x.Id == user.Id,
                Builders<User>.Update
                    .Set(x => x.PasswordHash, BCrypt.Net.BCrypt.HashPassword(request.NewPassword))
                    .Unset(x => x.PasswordResetTokenHash)
                    .Unset(x => x.PasswordResetExpiresAt)
                    .Set(x => x.UpdatedAt, now),
                cancellationToken: ct);
        }

        public async Task ChangePasswordAsync(string userId, ChangePasswordRequest request, CancellationToken ct = default)
        {
            Guard.ValidId(userId, "User");
            var user = await _db.Users.Find(x => x.Id == userId && x.IsActive).FirstOrDefaultAsync(ct)
                ?? throw new UnauthorizedException();

            if (!VerifyPassword(request.CurrentPassword, user.PasswordHash))
                throw new BadRequestException("Current password is incorrect.");

            await _db.Users.UpdateOneAsync(x => x.Id == user.Id,
                Builders<User>.Update
                    .Set(x => x.PasswordHash, BCrypt.Net.BCrypt.HashPassword(request.NewPassword))
                    .Set(x => x.UpdatedAt, DateTime.UtcNow),
                cancellationToken: ct);
        }

        private async Task<AuthResponse> BuildAuthResponseAsync(User user, CancellationToken ct)
        {
            var requiresUpload = false;
            if (user.Role == UserRoles.User)
                requiresUpload = !await _db.Photos.Find(x => x.UserId == user.Id).AnyAsync(ct);

            return new AuthResponse
            {
                Token = _jwt.GenerateToken(user),
                ExpiresInMinutes = _jwt.ExpiryMinutes,
                User = user.ToProfileDto(),
                RequiresInitialPhotoUpload = requiresUpload
            };
        }

        private static bool VerifyPassword(string password, string hash)
        {
            try { return !string.IsNullOrEmpty(hash) && BCrypt.Net.BCrypt.Verify(password, hash); }
            catch (BCrypt.Net.SaltParseException) { return false; }
        }
    }
}
