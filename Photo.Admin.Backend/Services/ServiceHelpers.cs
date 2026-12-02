using System.Security.Cryptography;
using System.Text;
using MongoDB.Bson;
using Photo.Admin.Backend.DTOs;
using Photo.Admin.Backend.Exceptions;
using Photo.Admin.Backend.Models;

namespace Photo.Admin.Backend.Services
{
    internal static class Guard
    {
        /// <summary>Rejects malformed ids up front (otherwise the Mongo serializer throws a 500).</summary>
        public static void ValidId(string? id, string entity)
        {
            if (string.IsNullOrWhiteSpace(id) || !ObjectId.TryParse(id, out _))
                throw new NotFoundException(entity, id ?? string.Empty);
        }

        public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

        public static string Sha256(string value) =>
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

        public static (int skip, int take) Paging(PagedQuery q)
        {
            var page = Math.Max(1, q.Page);
            var size = Math.Clamp(q.PageSize, 1, 200);
            return ((page - 1) * size, size);
        }
    }

    internal static class Mapping
    {
        public static T FillProfile<T>(this T dto, User u) where T : UserProfileDto
        {
            dto.Id = u.Id;
            dto.FullName = u.FullName;
            dto.Age = u.Age;
            dto.Gender = u.Gender;
            dto.Address = u.Address;
            dto.Country = u.Country;
            dto.State = u.State;
            dto.Pincode = u.Pincode;
            dto.PhotographyClub = u.PhotographyClub;
            dto.IsdCode = u.IsdCode;
            dto.MobileNumber = u.MobileNumber;
            dto.Email = u.Email;
            dto.Role = u.Role;
            dto.JuryNumber = u.JuryNumber;
            dto.CreatedAt = u.CreatedAt;
            dto.UpdatedAt = u.UpdatedAt;
            return dto;
        }

        public static UserProfileDto ToProfileDto(this User u) => new UserProfileDto().FillProfile(u);

        public static AdminUserDto ToAdminUserDto(this User u, int photoCount)
        {
            var dto = new AdminUserDto().FillProfile(u);
            dto.IsActive = u.IsActive;
            dto.PhotoCount = photoCount;
            dto.LastLoginAt = u.LastLoginAt;
            dto.TermsAcceptedAt = u.TermsAcceptedAt;
            return dto;
        }

        public static T FillPhoto<T>(this T dto, ContestPhoto p, string imageUrl, bool isEditable) where T : PhotoDto
        {
            dto.Id = p.Id;
            dto.Theme = p.Theme;
            dto.Title = p.Title;
            dto.Description = p.Description;
            dto.Country = p.Country;
            dto.Location = p.Location;
            dto.HasAward = p.HasAward;
            dto.AwardDetails = p.AwardDetails;
            dto.ImageUrl = imageUrl;
            dto.OriginalFileName = p.OriginalFileName;
            dto.FileSizeBytes = p.FileSizeBytes;
            dto.IsEditable = isEditable;
            dto.CreatedAt = p.CreatedAt;
            dto.UpdatedAt = p.UpdatedAt;
            return dto;
        }

        public static AdminPhotoDto ToAdminPhotoDto(this ContestPhoto p, string imageUrl, User? owner)
        {
            var dto = new AdminPhotoDto().FillPhoto(p, imageUrl, isEditable: false);
            dto.Status = p.Status;
            dto.UserId = p.UserId;
            dto.PhotographerName = owner?.FullName ?? string.Empty;
            dto.PhotographerEmail = owner?.Email ?? string.Empty;
            dto.ReviewedAt = p.ReviewedAt;
            dto.ReviewNotes = p.ReviewNotes;
            return dto;
        }

        public static JuryPhotoDto ToJuryPhotoDto(this ContestPhoto p, string imageUrl, JuryScore? myScore) => new()
        {
            PhotoId = p.Id,
            Theme = p.Theme,
            Title = p.Title,
            Description = p.Description,
            Country = p.Country,
            Location = p.Location,
            HasAward = p.HasAward,
            AwardDetails = p.AwardDetails,
            ImageUrl = imageUrl,
            MyScore = myScore?.Score,
            MyComments = myScore?.Comments,
            ScoredAt = myScore?.UpdatedAt ?? myScore?.CreatedAt
        };
    }
}
