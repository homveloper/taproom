using Microsoft.AspNetCore.Mvc;
using Taproom.Models.DTOs;
using Taproom.Services;
using ErrorOr;

namespace Taproom.Api;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly IUserSessionService _sessionService;

    public AuthController(IUserSessionService sessionService)
    {
        _sessionService = sessionService;
    }

    [HttpPost("session")]
    public async Task<ActionResult<SessionResponse>> CreateSession([FromBody] SessionRequest request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(new ErrorResponse(
                "Validation failed",
                "VALIDATION_ERROR",
                ModelState
            ));
        }

        var nicknameValidationResult = await _sessionService.IsValidNickname(request.Nickname);
        if (nicknameValidationResult.IsError)
        {
            var error = nicknameValidationResult.FirstError;
            return error.Type switch
            {
                ErrorType.Validation => BadRequest(new ErrorResponse(error.Description, "VALIDATION_ERROR")),
                ErrorType.Unauthorized => Unauthorized(new ErrorResponse(error.Description, "UNAUTHORIZED")),
                ErrorType.NotFound => NotFound(new ErrorResponse(error.Description, "NOT_FOUND")),
                ErrorType.Conflict => BadRequest(new ErrorResponse(error.Description, "CONFLICT")),
                _ => StatusCode(500, new ErrorResponse("Internal error", "INTERNAL_ERROR"))
            };
        }

        // Check for existing session from cookie
        string? existingSessionId = null;
        if (Request.Cookies.TryGetValue("TaproomSession", out var sessionCookie))
        {
            existingSessionId = sessionCookie;
        }

        var sessionResult = await _sessionService.CreateOrUpdateSessionAsync(request.Nickname, existingSessionId);

        return sessionResult.Match(
            session =>
            {
                // Set session cookie
                var cookieOptions = new CookieOptions
                {
                    HttpOnly = true,
                    Secure = true,
                    SameSite = SameSiteMode.Strict,
                    Expires = DateTimeOffset.UtcNow.AddDays(7)
                };
                Response.Cookies.Append("TaproomSession", session.Id, cookieOptions);

                return Ok(SessionResponse.FromSession(session));
            },
            errors => errors[0].Type switch
            {
                ErrorType.Validation => BadRequest(new ErrorResponse(errors[0].Description, "VALIDATION_ERROR")),
                ErrorType.Unauthorized => Unauthorized(new ErrorResponse(errors[0].Description, "UNAUTHORIZED")),
                ErrorType.NotFound => NotFound(new ErrorResponse(errors[0].Description, "NOT_FOUND")),
                ErrorType.Conflict => BadRequest(new ErrorResponse(errors[0].Description, "CONFLICT")),
                _ => StatusCode(500, new ErrorResponse("Internal error", "INTERNAL_ERROR"))
            }
        );
    }
}