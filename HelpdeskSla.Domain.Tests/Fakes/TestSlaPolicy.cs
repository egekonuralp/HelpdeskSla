using HelpdeskSla.Application.Common.Options;
using HelpdeskSla.Application.Interfaces;
using HelpdeskSla.Application.Services;
using Microsoft.Extensions.Options;

namespace HelpdeskSla.Domain.Tests.Fakes;

public static class TestSlaPolicy
{
    public static ISlaPolicy Default { get; } = 
        new SlaPolicy(Options.Create(new SlaOptions()));
}