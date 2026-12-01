using HelpdeskSla.Domain.Enums;
using System.ComponentModel.DataAnnotations;

namespace HelpdeskSla.Api.DTOs;

public sealed class ChangeTicketPriorityRequest
{
    [Required]
    public TicketPriority? Priority { get; set; }
}