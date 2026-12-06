using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PeopleAPI.Data;
using PeopleAPI.DTOs;
using PeopleAPI.Models;
using PeopleAPI.Models.DTOs;
using System.Net.Http.Headers;

namespace PeopleAPI.Controllers
{
    [ApiController]
    [Route("api/profile")]
    public class ProfileController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly HttpClient _httpClient;

        public ProfileController(ApplicationDbContext context, IHttpClientFactory httpClientFactory)
        {
            _context = context;
            _httpClient = httpClientFactory.CreateClient();
        }

        private async Task<UserDto?> GetUserFromIdentityAPI(string token)
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, "http://identity-api:8080/api/Auth/me");
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

                using var response = await _httpClient.SendAsync(request);
                if (!response.IsSuccessStatusCode)
                    return null;

                return await response.Content.ReadFromJsonAsync<UserDto>();
            }
            catch
            {
                return null;
            }
        }

        /// <summary>Returns the caller's profile with their friends; creates the profile on first access.</summary>
        [HttpGet]
        public async Task<IActionResult> GetCurrentUserProfile([FromHeader(Name = "Authorization")] string authHeader)
        {
            if (string.IsNullOrEmpty(authHeader) || !authHeader.StartsWith("Bearer "))
                return Unauthorized("Brak tokena autoryzacyjnego.");

            var identityUser = await GetUserFromIdentityAPI(authHeader.Substring(7));
            if (string.IsNullOrEmpty(identityUser?.Id))
                return Unauthorized("Nie można zweryfikować użytkownika.");

            var userProfile = await _context.Profiles.FirstOrDefaultAsync(p => p.UserId == identityUser.Id);
            if (userProfile == null)
            {
                userProfile = new Profile
                {
                    Id = Guid.NewGuid().ToString(),
                    UserId = identityUser.Id,
                    FullName = string.IsNullOrWhiteSpace(identityUser.FullName) ? "Nowy Użytkownik" : identityUser.FullName,
                    Email = identityUser.Email ?? "",
                    Bio = "",
                    Location = "",
                    ProfilePictureUrl = ""
                };

                _context.Profiles.Add(userProfile);
                await _context.SaveChangesAsync();
            }

            return Ok(await ToUserDto(userProfile));
        }

        [HttpPut]
        public async Task<IActionResult> UpdateProfile([FromHeader(Name = "Authorization")] string authHeader, [FromBody] UpdateProfileDto updatedProfile)
        {
            if (string.IsNullOrEmpty(authHeader) || !authHeader.StartsWith("Bearer "))
                return Unauthorized("Brak tokena autoryzacyjnego.");

            var identityUser = await GetUserFromIdentityAPI(authHeader.Substring(7));
            if (string.IsNullOrEmpty(identityUser?.Id))
                return Unauthorized("Nie można zweryfikować użytkownika.");

            var profile = await _context.Profiles.FirstOrDefaultAsync(p => p.UserId == identityUser.Id);
            if (profile == null)
                return NotFound("Profil nie istnieje.");

            profile.FullName = updatedProfile.FullName;
            profile.Email = updatedProfile.Email ?? profile.Email;
            profile.Bio = updatedProfile.Bio ?? profile.Bio;
            profile.Location = updatedProfile.Location ?? profile.Location;
            profile.ProfilePictureUrl = updatedProfile.ProfilePictureUrl ?? profile.ProfilePictureUrl;

            await _context.SaveChangesAsync();
            return Ok(await ToUserDto(profile));
        }

        private async Task<UserDto> ToUserDto(Profile profile)
        {
            var friendIds = await _context.Friendships
                .Where(f => f.UserId == profile.UserId || f.FriendId == profile.UserId)
                .Select(f => f.UserId == profile.UserId ? f.FriendId : f.UserId)
                .ToListAsync();

            var friends = await _context.Profiles
                .Where(p => friendIds.Contains(p.UserId))
                .OrderBy(p => p.FullName)
                .Select(p => new FriendDto { Id = p.UserId, FullName = p.FullName })
                .ToListAsync();

            return new UserDto { Id = profile.UserId, FullName = profile.FullName, Email = profile.Email, Friends = friends };
        }
    }
}
