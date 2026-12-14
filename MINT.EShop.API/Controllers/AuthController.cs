using Microsoft.AspNetCore.Mvc;
using MINT.EShop.API.Wrappers;
using MINT.EShop.Business.DTOs.Identity;
using MINT.EShop.Business.Interfaces;

namespace MINT.EShop.API.Controllers
{
    [Route("api/v1/[controller]")]
    [ApiController]
    [Produces("application/json")]
    public class AuthController(IAuthService authService) : ControllerBase
    {
        /// <summary>
        /// Вхід в систему.
        /// </summary>
        /// <param name="request">LoginRequest (поля: Email, Password)</param>
        /// <returns>Об'єкт LoginResponse у форматі APIResponse</returns>
        /// <response code="200">Користувача знайдено.</response>
        /// <response code="400">Некоректно введені дані.</response>
        /// <response code="401">Користувача не знайдено.</response>
        [HttpPost("login")]
        [ProducesResponseType(typeof(APIResponse<LoginResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(APIResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(APIResponse), StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> Login([FromBody] LoginRequest request)
        {
            // Отримуємо результат бізнес-логіки
            var result = await authService.LoginAsync(request);

            // Перевіряємо на null
            if (result == null)
            {
                return Unauthorized(APIResponse.FailureResponse("Invalid email or password"));
            }

            // Формуємо відповідь у форматі ApiResponse та надсилаємо її
            var response = APIResponse<LoginResponse>.SuccessResponse(result);
            return Ok(response);
        }
        
        /// <summary>
        /// Оновити токен доступу.
        /// </summary>
        /// <param name="request">RefreshRequest (поля: AccessToken, RefreshToken)</param>
        /// <returns>Об'єкт LoginResponse у форматі APIResponse</returns>
        /// <response code="200">Токен успішно оновлено.</response>
        /// <response code="400">Некоректно введені дані.</response>
        /// <response code="401">Введено невалідні токени.</response>
        [HttpPost("refresh")]
        [ProducesResponseType(typeof(APIResponse<LoginResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(APIResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(APIResponse), StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> RefreshToken([FromBody] RefreshRequest request)
        {
            // Отримуємо результат бізнес-логіки
            var result = await authService.RefreshTokenAsync(request);

            // Формуємо відповідь у форматі ApiResponse та надсилаємо її
            var response = APIResponse<LoginResponse>.SuccessResponse(result);
            return Ok(response);
        }

        /// <summary>
        /// Видалити поточну сесію
        /// </summary>
        /// <param name="request">LogoutRequest (поля: RefreshToken)</param>
        /// <returns>Результат операції</returns>
        /// <response code="200">Сесію видалено.</response>
        [HttpPost("logout")]
        [ProducesResponseType(typeof(APIResponse), StatusCodes.Status200OK)]
        public async Task<IActionResult> Logout([FromBody] LogoutRequest request)
        {
            await authService.LogoutAsync(request.RefreshToken);

            var response = APIResponse.SuccessResponse();
            return Ok(response);
        }
    }
}
