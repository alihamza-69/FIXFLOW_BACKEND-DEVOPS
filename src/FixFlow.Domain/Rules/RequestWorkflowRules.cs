using FixFlow.Domain.Enums;
using FixFlow.Domain.Exceptions;

namespace FixFlow.Domain.Rules;

/// <summary>
/// Centralizes state transitions and role-level workflow rules for service requests.
/// </summary>
public static class RequestWorkflowRules
{
    private static readonly Dictionary<RequestStatus, RequestStatus[]> AllowedTransitions = new()
    {
        [RequestStatus.Pending] = [RequestStatus.Assigned, RequestStatus.Closed],
        [RequestStatus.Assigned] = [RequestStatus.InProgress, RequestStatus.Resolved, RequestStatus.Assigned],
        [RequestStatus.InProgress] = [RequestStatus.Resolved],
        [RequestStatus.Resolved] = [RequestStatus.Closed, RequestStatus.InProgress],
        [RequestStatus.Closed] = []
    };

    public static bool CanTransition(RequestStatus current, RequestStatus next)
    {
        return AllowedTransitions.TryGetValue(current, out var allowed) && allowed.Contains(next);
    }

    public static void EnsureValidTransition(RequestStatus current, RequestStatus next, UserRole actorRole)
    {
        if (!CanTransition(current, next))
        {
            throw new DomainException($"Invalid workflow transition from {current} to {next}.");
        }

        switch (next)
        {
            case RequestStatus.Assigned:
                if (actorRole != UserRole.Administrator)
                    throw new ForbiddenException("Only an Administrator can assign a request.");
                break;

            case RequestStatus.InProgress:
                if (actorRole == UserRole.Requester && current != RequestStatus.Resolved)
                    throw new ForbiddenException("Requesters cannot move a request into In Progress.");
                break;

            case RequestStatus.Resolved:
                if (actorRole == UserRole.Requester)
                    throw new ForbiddenException("Only Technicians or Administrators can mark a request as Resolved.");
                break;

            case RequestStatus.Closed:
                if (actorRole == UserRole.Technician)
                    throw new ForbiddenException("Technicians cannot close requests directly; the Requester or Administrator closes resolved requests.");
                break;
        }
    }
}
