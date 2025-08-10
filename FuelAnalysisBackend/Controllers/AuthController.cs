using Microsoft.AspNetCore.Mvc;
using FuelAnalysisBackend.Services;
using FuelAnalysisBackend.Models;

namespace FuelAnalysisBackend.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly IAuthService _authService;

        public AuthController(IAuthService authService)
        {
            _authService = authService;
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginRequest request)
        {
            try
            {
                var result = await _authService.LoginAsync(request);
                if (result != null)
                {
                    return Ok(result);
                }
                return Unauthorized(new { message = "Geçersiz kullanıcı adı veya şifre" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Sunucu hatası", error = ex.Message });
            }
        }

        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] RegisterRequest request)
        {
            try
            {
                var result = await _authService.RegisterAsync(request);
                if (result != null)
                {
                    return Ok(result);
                }
                return BadRequest(new { message = "Kullanıcı zaten mevcut" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Sunucu hatası", error = ex.Message });
            }
        }
    }
} 