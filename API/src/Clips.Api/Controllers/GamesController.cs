using Clips.Api.Extensions;
using Clips.Application.DTOs.Common;
using Clips.Application.DTOs.Game;
using Clips.Application.Interfaces;
using Clips.Application.models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Clips.Api.Controllers;

[Route("api/games")]
[ApiController]
public class GamesController : ControllerBase
{
    private readonly IGameService _gameService;

    public GamesController(IGameService gameService)
    {
        _gameService = gameService;
    }

    [HttpGet]
    [ProducesResponseType(
        typeof(ApiResponseGeneric<PagedResult<GameDto>>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetAll(
        [FromQuery] GameQuery query,
        CancellationToken cancellationToken)
    {
        var result = await _gameService.GetGamesAsync(query, cancellationToken);

        return result.ToActionResult();
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(
        typeof(ApiResponseGeneric<GameDto>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(
        int id,
        CancellationToken cancellationToken)
    {
        var result = await _gameService.GetByIdAsync(id, cancellationToken);

        return result.ToActionResult();
    }

    [HttpPost]
    [Authorize(Roles = "ADMIN")]
    [ProducesResponseType(
        typeof(ApiResponseGeneric<GameDto>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(
        [FromBody] CreateGameDto model,
        CancellationToken cancellationToken)
    {
        var result = await _gameService.CreateAsync(model, cancellationToken);

        return result.ToActionResult();
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "ADMIN")]
    [ProducesResponseType(
        typeof(ApiResponseGeneric<GameDto>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(
        int id,
        [FromBody] UpdateGameDto model,
        CancellationToken cancellationToken)
    {
        var result = await _gameService.UpdateAsync(
            id,
            model,
            cancellationToken);

        return result.ToActionResult();
    }

    [HttpPut("{id:int}/cover")]
    [Authorize(Roles = "ADMIN")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(
        typeof(ApiResponseGeneric<GameDto>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateCover(
        int id,
        IFormFile? cover,
        CancellationToken cancellationToken)
    {
        if (cover is null || cover.Length == 0)
        {
            return ApiResponse
                .Fail("A cover image is required.", ApiErrorType.Validation)
                .ToActionResult();
        }

        await using var stream = cover.OpenReadStream();

        var result = await _gameService.UpdateCoverAsync(
            id,
            stream,
            cover.FileName,
            cover.ContentType,
            cover.Length,
            cancellationToken);

        return result.ToActionResult();
    }

    [HttpDelete("{id:int}/cover")]
    [Authorize(Roles = "ADMIN")]
    [ProducesResponseType(
        typeof(ApiResponseGeneric<GameDto>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteCover(
        int id,
        CancellationToken cancellationToken)
    {
        var result = await _gameService.DeleteCoverAsync(id, cancellationToken);

        return result.ToActionResult();
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "ADMIN")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(
        int id,
        CancellationToken cancellationToken)
    {
        var result = await _gameService.DeleteAsync(id, cancellationToken);

        return result.ToActionResult();
    }
}
