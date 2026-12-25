using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PeopleAPI.Data;
using PeopleAPI.DTOs;
using PeopleAPI.Models;
using System;
using System.Linq;
using System.Net.Http.Headers;
using System.Threading.Tasks;

namespace PeopleAPI.Controllers
{
    [ApiController]
    [Route("api/people")]
    public class PeopleController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly HttpClient _httpClient;

        public PeopleController(ApplicationDbContext context, IHttpClientFactory httpClientFactory)
        {
            _context = context;
            _httpClient = httpClientFactory.CreateClient();
        }

        private async Task<string?> GetUserIdFromIdentityAPI(string token)
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, "http://identity-api:8080/api/Auth/me");
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

                using var response = await _httpClient.SendAsync(request);
                if (!response.IsSuccessStatusCode)
                    return null;

                var userDto = await response.Content.ReadFromJsonAsync<UserDto>();
                return userDto?.Id;
            }
            catch
            {
                return null;
            }
        }

        [HttpGet("suggested")]
        public async Task<IActionResult> GetSuggestedFriends([FromHeader(Name = "Authorization")] string authHeader)
        {
            if (string.IsNullOrEmpty(authHeader) || !authHeader.StartsWith("Bearer "))
                return Unauthorized("Missing authorization token.");

            var token = authHeader.Substring(7);
            var userId = await GetUserIdFromIdentityAPI(token);

            if (string.IsNullOrEmpty(userId))
                return Unauthorized("Could not verify the user.");

            var friendIds = await _context.Friendships
                .Where(f => f.UserId == userId || f.FriendId == userId)
                .Select(f => f.UserId == userId ? f.FriendId : f.UserId)
                .ToListAsync();

            var suggestions = await _context.Profiles
                .Where(p => p.UserId != userId && !friendIds.Contains(p.UserId))
                .OrderBy(p => p.FullName)
                .Take(10)
                .Select(p => new UserDto { Id = p.UserId, FullName = p.FullName, Email = p.Email })
                .ToListAsync();

            return Ok(suggestions);
        }

        [HttpPost("{friendId}/add")]
        public async Task<IActionResult> AddFriend(
            [FromHeader(Name = "Authorization")] string authHeader,
            string friendId)
        {
            if (string.IsNullOrEmpty(authHeader) || !authHeader.StartsWith("Bearer "))
                return Unauthorized("Missing authorization token.");

            var token = authHeader.Substring(7);
            var userId = await GetUserIdFromIdentityAPI(token);

            if (string.IsNullOrEmpty(userId))
                return Unauthorized("Could not verify the user.");

            if (userId == friendId)
                return BadRequest("You cannot add yourself as a friend.");

            var userProfile = await _context.Profiles.FirstOrDefaultAsync(p => p.UserId == userId);
            var friendProfile = await _context.Profiles.FirstOrDefaultAsync(p => p.UserId == friendId);

            if (userProfile == null || friendProfile == null)
                return NotFound("User or friend not found.");

            var existingFriendship = await _context.Friendships.FirstOrDefaultAsync(f =>
                (f.UserId == userId && f.FriendId == friendId) ||
                (f.UserId == friendId && f.FriendId == userId));

            if (existingFriendship != null)
                return BadRequest("You are already friends.");

            var friendship = new Friendship
            {
                Id = Guid.NewGuid().ToString(),
                UserId = userId,
                FriendId = friendId
            };

            _context.Friendships.Add(friendship);
            await _context.SaveChangesAsync();

            return Ok("Friend added.");
        }
    }
}
