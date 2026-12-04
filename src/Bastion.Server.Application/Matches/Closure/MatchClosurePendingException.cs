using System;

namespace Bastion.Server.Application.Matches.Closure;

public sealed class MatchClosurePendingException : Exception
{
    public MatchClosurePendingException(string incidentId)
        : base($"The closure of the match is pending and is tried again. IncidentId={incidentId}")
    {
        ArgumentNullException.ThrowIfNull(incidentId);

        IncidentId = incidentId;
    }

    public MatchClosurePendingException(string incidentId, Exception innerException)
        : base($"The closure of the match is pending and is tried again. IncidentId={incidentId}", innerException)
    {
        ArgumentNullException.ThrowIfNull(incidentId);
        ArgumentNullException.ThrowIfNull(innerException);

        IncidentId = incidentId;
    }

    public string IncidentId { get; }
}
