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
            dto.ContestantNumber = u.ContestantNumber;
            dto.Salutation = u.Salutation;
            dto.FirstName = u.FirstName;
            dto.MiddleName = u.MiddleName;
            dto.LastName = u.LastName;
            dto.DateOfBirth = u.DateOfBirth.HasValue ? DateOnly.FromDateTime(u.DateOfBirth.Value) : null;
            dto.PhotographicHonours = u.PhotographicHonours;
            dto.City = u.City;
            dto.CountryCode = u.CountryCode;
            dto.MobileCountryCode = u.MobileCountryCode;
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
            dto.TermsAcceptedEdition = u.TermsAcceptedEdition;
            return dto;
        }

        public static T FillPhoto<T>(this T dto, ContestPhoto p, string imageUrl, bool isEditable) where T : PhotoDto
        {
            dto.Id = p.Id;
            dto.EntryCode = p.EntryCode;
            dto.Theme = p.Theme;
            dto.Title = p.Title;
            dto.Description = p.Description;
            dto.Country = p.Country;
            dto.Location = p.Location;
            dto.CameraModel = p.CameraModel;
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

        /// <summary>
        /// Admin view of a photograph. <paramref name="judgingImageUrl"/> must be the metadata-free judging copy.
        /// While <paramref name="revealed"/> is false only the entry code, image and curation fields are filled in:
        /// no contestant id/name/number, no contestant-written text (title, description, location, award details,
        /// file name) and no upload times — upload times would let photographs be grouped by who uploaded them.
        /// </summary>
        public static AdminPhotoDto ToAdminPhotoDto(this ContestPhoto p, string judgingImageUrl, User? owner, bool revealed)
        {
            var dto = new AdminPhotoDto
            {
                Id = p.Id,
                EntryCode = p.EntryCode,
                Theme = p.Theme,
                Status = p.Status,
                HasAward = p.HasAward,
                ImageUrl = judgingImageUrl,
                FileSizeBytes = p.FileSizeBytes,
                ReviewedAt = p.ReviewedAt,
                ReviewNotes = p.ReviewNotes,
                IdentityRevealed = revealed
            };
            if (!revealed) return dto;

            dto.Title = p.Title;
            dto.Description = p.Description;
            dto.Country = p.Country;
            dto.Location = p.Location;
            dto.CameraModel = p.CameraModel;
            dto.AwardDetails = p.AwardDetails;
            dto.OriginalFileName = p.OriginalFileName;
            dto.CreatedAt = p.CreatedAt;
            dto.UpdatedAt = p.UpdatedAt;
            dto.UserId = p.UserId;
            dto.ContestantNumber = owner?.ContestantNumber;
            dto.PhotographerName = owner?.FullName ?? string.Empty;
            dto.PhotographerEmail = owner?.Email ?? string.Empty;
            return dto;
        }

        /// <summary>Jury view: entry code, judging image and the jury member's own score only.</summary>
        public static JuryPhotoDto ToJuryPhotoDto(this ContestPhoto p, string judgingImageUrl, JuryScore? myScore) => new()
        {
            PhotoId = p.EntryCode ?? string.Empty,
            EntryCode = p.EntryCode ?? string.Empty,
            Theme = p.Theme,
            ImageUrl = judgingImageUrl,
            MyScore = myScore?.Score,
            MyComments = myScore?.Comments,
            ScoredAt = myScore?.UpdatedAt ?? myScore?.CreatedAt
        };
    }
}
