using System.ComponentModel.DataAnnotations;
using FlooringManager.Domain.Jobs;

namespace FlooringManager.Application.Jobs;

public sealed record CreateJobNoteRequest(
    [Required(ErrorMessage = "A note needs some text."), MaxLength(JobNote.MaxTextLength)] string Text);

public sealed record JobNoteResponse(
    Guid Id,
    Guid JobId,
    string Text,
    Guid AuthorUserId,
    string AuthorName,
    DateTimeOffset CreatedAt);
