using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using Photo.Admin.Backend.DTOs;
using Photo.Admin.Backend.Exceptions;
using Photo.Admin.Backend.Interface;
using Photo.Admin.Backend.Models;
using Photo.Admin.Backend.Models.Response;

namespace Photo.Admin.Backend.Services
{
    public class AuthService : IAuthService
    {
        private readonly MongoDbContext _db;
        private readonly IJwtService _jwt;
        private readonly IEmailSender _email;
        private readonly AppOptions _app;
        private readonly RegistrationOptions _registration;
        private readonly TimeProvider _clock;
        private readonly IEntryCodeService _codes;
        private readonly ILogger<AuthService> _logger;

        public AuthService(MongoDbContext db, IJwtService jwt, IEmailSender email, IOptions<AppOptions> app,
            IOptions<RegistrationOptions> registration, TimeProvider clock, IEntryCodeService codes, ILogger<AuthService> logger)
        {
            _codes = codes;
            _db = db;
            _jwt = jwt;
            _email = email;
            _app = app.Value;
            _registration = registration.Value;
            _clock = clock;
            _logger = logger;
        }

        public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
        {
            var email = Guard.NormalizeEmail(request.Email);
            var user = await _db.Users.Find(x => x.Email == email).FirstOrDefaultAsync(ct);

            // Specific messages by explicit, accepted business decision: they reveal whether an email is
            // registered (account enumeration). The "auth" rate limit (10/min per client) is the mitigation.
            // "Both incorrect" cannot be told apart from "email incorrect": an unknown email has no password
            // to compare against, so it always gets EmailIncorrectMessage.
            if (user == null)
                throw new UnauthorizedException(EmailIncorrectMessage);
            if (!VerifyPassword(request.Password, user.PasswordHash))
                throw new UnauthorizedException(PasswordIncorrectMessage);

            if (!user.IsActive)
                throw new ForbiddenException("Your account is deactivated. Please contact support.");

            await _db.Users.UpdateOneAsync(x => x.Id == user.Id,
                Builders<User>.Update.Set(x => x.LastLoginAt, DateTime.UtcNow), cancellationToken: ct);

            return await BuildAuthResponseAsync(user, ct);
        }

        /// <summary>
        /// Registration step 1 (the form). The request has already passed the DataAnnotations rules on
        /// <see cref="RegisterRequest"/>; this re-checks the rules that depend on the server clock and the database,
        /// saves the contestant and returns a JWT so the client can continue to the mandatory first photo upload.
        /// The contestant counts as fully registered only once that first photo exists (RequiresInitialPhotoUpload).
        /// </summary>
        public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
        {
            // No opening/closing-date check: registration is open whenever the page is reachable. The Admin team
            // controls access by enabling/disabling the registration link on the DJMPC website.
            // "today" is still needed for the age rule below.
            var today = RegistrationCalendar.Today(_registration, _clock);

            // Defence in depth: the DTO attributes already checked these, but the age rule must use the
            // same server date that is recorded, and the phone number is needed in normalised form.
            var dob = request.DateOfBirth!.Value;
            if (dob > RegistrationCalendar.LatestEligibleBirthDate(today, _registration.MinimumAge))
                throw Field(nameof(RegisterRequest.DateOfBirth),
                    $"You must have completed {_registration.MinimumAge} years of age on the date of registration.");

            if (!MobileNumberParser.TryParse(request.MobileCountryCode, request.IsdCode, request.MobileNumber, out var phone, out var phoneError))
                throw Field(nameof(RegisterRequest.MobileNumber), phoneError);

            var countryCode = Countries.CodeOf(request.Country)
                ?? throw Field(nameof(RegisterRequest.Country), "Select a country from the list.");

            var email = Guard.NormalizeEmail(request.Email);
            if (await _db.Users.Find(x => x.Email == email).AnyAsync(ct))
                throw new ConflictException(RegistrationRules.EmailExistsMessage);

            var now = DateTime.UtcNow;
            var nameParts = new[] { request.FirstName, request.MiddleName, request.LastName }.Where(s => !string.IsNullOrWhiteSpace(s));
            var user = new User
            {
                Salutation = request.Salutation,
                FirstName = request.FirstName,
                MiddleName = request.MiddleName,
                LastName = request.LastName,
                FullName = string.Join(" ", nameParts),
                DateOfBirth = dob.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
                Age = RegistrationCalendar.AgeOn(dob, today),
                Gender = Enum.Parse<Gender>(request.Gender),
                // Optional: none selected is stored as an empty array.
                PhotographicHonours = (request.PhotographicHonours ?? new List<string>()).Select(h => h.Trim()).ToList(),
                PhotographyClub = request.PhotographyClub,
                Address = request.Address,
                City = request.City,
                State = request.State,
                Pincode = request.Zipcode.ToUpperInvariant(),
                Country = Countries.NameOf(countryCode),
                CountryCode = countryCode,
                IsdCode = request.IsdCode,
                MobileCountryCode = request.MobileCountryCode.ToUpperInvariant(),
                MobileNumber = MobileNumberParser.NationalNumber(phone!),
                MobileNumberE164 = MobileNumberParser.E164(phone!),
                Email = email,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
                Role = UserRoles.User,
                AcceptedTerms = true,
                TermsAcceptedAt = now,
                TermsAcceptedEdition = _registration.ContestEdition,
                // Taken from an atomic counter. A registration that then fails (e.g. duplicate email race) leaves a gap in the sequence.
                ContestantNumber = await _codes.NextContestantNumberAsync(ct),
                CreatedAt = now,
                LastLoginAt = now
            };

            try
            {
                await _db.Users.InsertOneAsync(user, cancellationToken: ct);
            }
            catch (MongoWriteException ex) when (ex.WriteError?.Category == ServerErrorCategory.DuplicateKey)
            {
                // Two simultaneous registrations with the same email: the unique index on "email" decides.
                throw new ConflictException(RegistrationRules.EmailExistsMessage);
            }

            _logger.LogInformation("New participant registered: {UserId} ({ContestantNumber})", user.Id, user.ContestantNumber);
            return await BuildAuthResponseAsync(user, ct);
        }

        /// <summary>Used by the registration form while the user types. Uniqueness is still enforced on insert.</summary>
        public async Task<EmailAvailabilityResponse> CheckEmailAvailabilityAsync(EmailAvailabilityRequest request, CancellationToken ct = default)
        {
            var email = Guard.NormalizeEmail(request.Email);
            var exists = await _db.Users.Find(x => x.Email == email).AnyAsync(ct);
            return new EmailAvailabilityResponse
            {
                Available = !exists,
                Message = exists ? RegistrationRules.EmailExistsMessage : null
            };
        }

        private static ValidationException Field(string field, string message) =>
            new(new List<ValidationError> { new() { Field = field, Message = message } });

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
                    .Inc(x => x.SessionVersion, 1) // a reset also ends every existing session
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

            if (request.NewPassword == request.CurrentPassword)
                throw new BadRequestException("The new password must be different from the current password.");

            // New hash + a new session version in one update: every token issued before this moment
            // (this browser, other tabs and other devices) stops working, so the user must log in again.
            await _db.Users.UpdateOneAsync(x => x.Id == user.Id,
                Builders<User>.Update
                    .Set(x => x.PasswordHash, BCrypt.Net.BCrypt.HashPassword(request.NewPassword))
                    .Inc(x => x.SessionVersion, 1)
                    .Set(x => x.UpdatedAt, DateTime.UtcNow),
                cancellationToken: ct);

            _logger.LogInformation("User {UserId} changed their password; existing sessions ended", user.Id);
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

        public const string EmailIncorrectMessage = "Email address is incorrect.";
        public const string PasswordIncorrectMessage = "Password is incorrect.";

        private static bool VerifyPassword(string password, string hash)
        {
            try { return !string.IsNullOrEmpty(hash) && BCrypt.Net.BCrypt.Verify(password, hash); }
            catch (BCrypt.Net.SaltParseException) { return false; }
        }
    }
}
