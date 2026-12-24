using ExpenseTracker.Domain.Household;

namespace ExpenseTracker.Application.Services;

/// <summary>The member a request or message comes from; empty for work the app does by itself.</summary>
public sealed class CurrentMember
{
    public int? Id { get; private set; }
    public string? Name { get; private set; }
    public bool IsOwner { get; private set; }
    public MemberRole Role { get; private set; }

    /// <summary>True for whoever may approve bills.</summary>
    public bool CanApprove => IsOwner || Role == MemberRole.Approver;

    /// <summary>True for whoever may see bank statements: the owner, approvers and accountants.</summary>
    public bool SeesBank => CanApprove || Role == MemberRole.Accountant;

    /// <summary>Sets who is acting.</summary>
    public void Use(int id, string name, bool isOwner, MemberRole role) => (Id, Name, IsOwner, Role) = (id, name, isOwner, role);

    /// <summary>The member's name; throws when nobody is signed in.</summary>
    public string RequireName() => Name ?? throw new InvalidOperationException("No member is signed in.");
}
