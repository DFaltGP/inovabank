using InovaBank.Application.Features.Documents.Commands.GenerateUploadUrl;
using InovaBank.Domain.Primitives;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace InovaBank.Api.Controllers;

public sealed class DocumentsController(IMediator _mediator) : ApiControllerBase
{
    /// <summary> Gera uma URL pré-assinada do S3 para upload direto de documentos. </summary>
    [HttpPost("upload-url")]
    [ProducesResponseType(typeof(ApiResponse<PresignedUrlResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GenerateUploadUrl([FromBody] GenerateUploadUrlCommand request)
    {
        var result = await _mediator.Send(request);

        return HandleResult(result);
    }
}
