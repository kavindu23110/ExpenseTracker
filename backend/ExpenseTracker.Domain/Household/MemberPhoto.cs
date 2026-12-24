using ExpenseTracker.Domain.Bills;

namespace ExpenseTracker.Domain.Household;

/// <summary>Checks a picture uploaded as a logo or photo.</summary>
public static class Picture
{
    public const int MaxBytes = 1024 * 1024;

    /// <summary>The picture's type, judged by its content.</summary>
    public static string TypeOf(byte[] data)
    {
        if (data.Length > MaxBytes) throw new DomainException("Choose a picture smaller than 1 MB.");
        return BillFileType.Detect(data) is { } type && type.StartsWith("image/", StringComparison.Ordinal) ? type : throw new DomainException("Choose a JPG, PNG or WEBP picture.");
    }
}

/// <summary>A member's photo, apart from the member because members are loaded on every request.</summary>
public sealed class MemberPhoto
{
    private MemberPhoto() { Data = []; Type = string.Empty; }

    /// <summary>Creates a member's photo; its Id is the member's.</summary>
    public MemberPhoto(int memberId, byte[] data)
    {
        Id = memberId;
        Type = Picture.TypeOf(data);
        Data = data;
    }

    public int Id { get; private set; }
    public byte[] Data { get; private set; }
    public string Type { get; private set; }

    /// <summary>Replaces the picture.</summary>
    public void Change(byte[] data)
    {
        Type = Picture.TypeOf(data);
        Data = data;
    }
}
