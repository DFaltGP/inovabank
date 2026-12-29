using InovaBank.Application.Features.Documents.Commands.GenerateUploadUrl;
using InovaBank.Application.Features.Documents.Commands.ValidateDocument;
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

    /// <summary> Valida um documento de KYC armazenado no S3 utilizando análise via IA. </summary>
    [HttpPost("validate")]
    [ProducesResponseType(typeof(ApiResponse<DocumentValidationResult>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ValidateDocument([FromBody] ValidateDocumentCommand request)
    {
        var result = await _mediator.Send(request);

        return HandleResult(result);
    }
}
