using Clips.Application.DTOs.Common;
using Clips.Application.DTOs.Game;
using Clips.Application.models;

namespace Clips.Application.Interfaces;

public interface IGameService
{
    Task<ApiResponseGeneric<PagedResult<GameDto>>> GetGamesAsync(
        GameQuery query,
        CancellationToken cancellationToken = default);

    Task<ApiResponseGeneric<GameDto>> GetByIdAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<ApiResponseGeneric<GameDto>> CreateAsync(
        CreateGameDto model,
        CancellationToken cancellationToken = default);

    Task<ApiResponseGeneric<GameDto>> UpdateAsync(
        int id,
        UpdateGameDto model,
        CancellationToken cancellationToken = default);

    Task<ApiResponseGeneric<GameDto>> UpdateCoverAsync(
        int id,
        Stream fileStream,
        string fileName,
        string contentType,
        long fileSize,
        CancellationToken cancellationToken = default);

    Task<ApiResponseGeneric<GameDto>> DeleteCoverAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<ApiResponse> DeleteAsync(
        int id,
        CancellationToken cancellationToken = default);
}
