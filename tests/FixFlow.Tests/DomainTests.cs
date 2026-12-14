using FixFlow.Domain.Enums;
using FixFlow.Domain.Exceptions;
using FixFlow.Domain.Rules;

namespace FixFlow.Tests;

public sealed class DomainTests
{
    [Fact]
    public void Workflow_Allows_Full_HappyPath_Transitions()
    {
        RequestWorkflowRules.EnsureValidTransition(RequestStatus.Pending, RequestStatus.Assigned, UserRole.Administrator);
        RequestWorkflowRules.EnsureValidTransition(RequestStatus.Assigned, RequestStatus.InProgress, UserRole.Technician);
        RequestWorkflowRules.EnsureValidTransition(RequestStatus.InProgress, RequestStatus.Resolved, UserRole.Technician);
        RequestWorkflowRules.EnsureValidTransition(RequestStatus.Resolved, RequestStatus.Closed, UserRole.Requester);
    }

    [Fact]
    public void Workflow_Rejects_Invalid_State_Jump()
    {
        Assert.Throws<DomainException>(() =>
            RequestWorkflowRules.EnsureValidTransition(RequestStatus.Pending, RequestStatus.Resolved, UserRole.Administrator));
    }

    [Fact]
    public void Workflow_Prevents_Requester_From_Assigning_Or_Resolving()
    {
        Assert.Throws<ForbiddenException>(() =>
            RequestWorkflowRules.EnsureValidTransition(RequestStatus.Pending, RequestStatus.Assigned, UserRole.Requester));

        Assert.Throws<ForbiddenException>(() =>
            RequestWorkflowRules.EnsureValidTransition(RequestStatus.InProgress, RequestStatus.Resolved, UserRole.Requester));
    }

    [Fact]
    public void Workflow_Prevents_Technician_From_Closing_Directly()
    {
        Assert.Throws<ForbiddenException>(() =>
            RequestWorkflowRules.EnsureValidTransition(RequestStatus.Resolved, RequestStatus.Closed, UserRole.Technician));
    }
}
