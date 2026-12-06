using Microsoft.AspNetCore.Mvc;
using SupportChat.Api.DTOs;
using SupportChat.Api.Services;

namespace SupportChat.Api.Controllers;

[ApiController]
[Route("api/conversations/{conversationId:guid}/messages")]
public class MessagesController : ControllerBase
{
    private readonly IChatService _chatService;

    public MessagesController(IChatService chatService)
    {
        _chatService = chatService;
    }

    [HttpPost]
    public async Task<IActionResult> SendMessage(
        Guid conversationId,
        [FromBody] SendMessageRequest request)
    {
        try
        {
            var message = await _chatService.SendMessageAsync(
                conversationId,
                request.ParticipantId,
                request.Content);

            return Ok(new
            {
                message.Id,
                message.ConversationId,
                message.SenderName,
                message.Content,
                message.SentAt
            });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new
            {
                message = ex.Message
            });
        }
    }
}
