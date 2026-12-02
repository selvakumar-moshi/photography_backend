using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Photo.Admin.Backend.DTOs;
using Photo.Admin.Backend.Interface;
using Photo.Admin.Backend.Models;

namespace Photo.Admin.Backend.Controllers
{
    /// <summary>Participant's own photographs (max 12, first upload mandatory).</summary>
    [Route("api/photos")]
    [Authorize(Roles = UserRoles.User)]
    public class PhotosController : BaseApiController
    {
        private readonly IPhotoService _photos;

        public PhotosController(IPhotoService photos)
        {
            _photos = photos;
        }

        [HttpGet]
        public async Task<IActionResult> GetMine(CancellationToken ct)
            => Success("Photos retrieved", await _photos.GetMyPhotosAsync(CurrentUserId, ct));

        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(string id, CancellationToken ct)
            => Success("Photo retrieved", await _photos.GetMyPhotoAsync(CurrentUserId, id, ct));

        /// <summary>Upload a photograph (also used for the mandatory initial upload).</summary>
        [HttpPost]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> Upload([FromForm] PhotoUploadRequest request, CancellationToken ct)
            => Success("Photo uploaded successfully", await _photos.UploadAsync(CurrentUserId, request, ct), 201);

        /// <summary>Update details and optionally replace the image. Only allowed while the photo is un-reviewed and submissions are open.</summary>
        [HttpPut("{id}")]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> Update(string id, [FromForm] PhotoUpdateRequest request, CancellationToken ct)
            => Success("Photo updated successfully", await _photos.UpdateAsync(CurrentUserId, id, request, ct));

        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(string id, CancellationToken ct)
        {
            await _photos.DeleteAsync(CurrentUserId, id, ct);
            return Success("Photo deleted");
        }
    }
}
