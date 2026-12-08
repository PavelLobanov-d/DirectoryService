namespace DirectoryService.Domain.Locations;

public sealed record LocationAttachmentId(Guid Value)
{
    public override string ToString() => Value.ToString();
}
