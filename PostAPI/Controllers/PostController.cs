using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PostAPI.Data;
using PostAPI.DTOs;
using PostAPI.Models;
using PostAPI.Models.DTOs;
using System.Net.Http.Headers;
using System.Security.Claims;

namespace PostAPI.Controllers
{
    [ApiController]
    [Route("api/posts")]
    public class PostController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly HttpClient _httpClient;

        public PostController(ApplicationDbContext context, IHttpClientFactory httpClientFactory)
        {
            _context = context;
            _httpClient = httpClientFactory.CreateClient();
        }

        private async Task<string?> GetUserIdFromIdentityAPI(string token) =>
            (await GetUserFromIdentityAPI(token))?.Id;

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

        private static string DisplayName(UserDto user) =>
            string.IsNullOrWhiteSpace(user.FullName) ? user.UserName ?? "Unknown" : user.FullName;

        [HttpGet]
        public async Task<IActionResult> GetAllPosts()
        {
            var posts = await _context.Posts
                .Include(p => p.Likes)
                .Include(p => p.Comments)
                .OrderByDescending(p => p.CreatedAt)
                .ToListAsync();

            return Ok(posts.Select(p => new PostDto
            {
                Id = p.Id,
                Content = p.Content,
                AuthorId = p.UserId,
                AuthorName = p.AuthorName ?? "Unknown",
                CreatedAt = p.CreatedAt,
                Likes = p.Likes.Count,
                Comments = p.Comments
                    .OrderBy(c => c.CreatedAt)
                    .Select(c => new CommentDto
                    {
                        Id = c.Id,
                        PostId = c.PostId,
                        UserId = c.UserId,
                        UserName = c.AuthorName ?? "Unknown",
                        Content = c.Content,
                        CreatedAt = c.CreatedAt
                    })
                    .ToList()
            }));
        }

        [HttpPost]
        public async Task<IActionResult> CreatePost(
            [FromHeader(Name = "Authorization")] string authHeader,
            [FromBody] CreatePostDto request)
        {
            if (string.IsNullOrEmpty(authHeader) || !authHeader.StartsWith("Bearer "))
                return Unauthorized("Brak tokena autoryzacyjnego.");

            var token = authHeader.Substring(7);
            var user = await GetUserFromIdentityAPI(token);

            if (string.IsNullOrEmpty(user?.Id))
                return Unauthorized("Nie można zweryfikować użytkownika.");

            var post = new Post
            {
                Id = Guid.NewGuid().ToString(),
                UserId = user.Id,
                AuthorName = DisplayName(user),
                Content = request.Content,
                CreatedAt = DateTime.UtcNow
            };

            _context.Posts.Add(post);
            await _context.SaveChangesAsync();

            return Ok(post);
        }

        [HttpPost("{postId}/comment")]
        public async Task<IActionResult> AddComment(
            [FromHeader(Name = "Authorization")] string authHeader,
            string postId,
            [FromBody] CreateCommentDto request)
        {
            if (string.IsNullOrEmpty(authHeader) || !authHeader.StartsWith("Bearer "))
                return Unauthorized("Brak tokena autoryzacyjnego.");

            var token = authHeader.Substring(7);
            var user = await GetUserFromIdentityAPI(token);

            if (string.IsNullOrEmpty(user?.Id))
                return Unauthorized("Nie można zweryfikować użytkownika.");

            var post = await _context.Posts.FindAsync(postId);
            if (post == null) return NotFound("Post nie znaleziony.");

            var comment = new Comment
            {
                Id = Guid.NewGuid().ToString(),
                PostId = postId,
                UserId = user.Id,
                AuthorName = DisplayName(user),
                Content = request.Content,
                CreatedAt = DateTime.UtcNow
            };

            _context.Comments.Add(comment);
            await _context.SaveChangesAsync();

            return Ok(comment);
        }

        [HttpPost("{postId}/like")]
        public async Task<IActionResult> LikePost(
            [FromHeader(Name = "Authorization")] string authHeader,
            string postId)
        {
            if (string.IsNullOrEmpty(authHeader) || !authHeader.StartsWith("Bearer "))
                return Unauthorized("Brak tokena autoryzacyjnego.");

            var token = authHeader.Substring(7);
            var userId = await GetUserIdFromIdentityAPI(token);

            if (string.IsNullOrEmpty(userId))
                return Unauthorized("Nie można zweryfikować użytkownika.");

            var post = await _context.Posts.Include(p => p.Likes).FirstOrDefaultAsync(p => p.Id == postId);
            if (post == null) return NotFound("Post nie znaleziony.");

            if (post.Likes.Any(l => l.UserId == userId))
                return BadRequest("Już polubiłeś ten post.");

            var like = new Like
            {
                Id = Guid.NewGuid().ToString(),
                PostId = postId,
                UserId = userId,
                LikedAt = DateTime.UtcNow
            };

            _context.Likes.Add(like);
            await _context.SaveChangesAsync();

            return Ok("Polubiono post.");
        }
    }
}
