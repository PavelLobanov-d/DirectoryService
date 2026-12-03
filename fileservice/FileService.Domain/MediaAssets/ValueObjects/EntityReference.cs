using CSharpFunctionalExtensions;
using Shared.Kernel.ErrorsShared;

namespace FileService.Domain.MediaAssets.ValueObjects;

public sealed record EntityReference
{
    private EntityReference(ExternalEntityType type, Guid id)
    {
        Type = type;
        Id = id;
    }

    public ExternalEntityType Type { get; }

    public Guid Id { get; }

    public static Result<EntityReference, Error> Create(ExternalEntityType type, Guid id)
    {
        if (id == Guid.Empty)
            return Error.Validation("media.entity_reference.id_required", "Идентификатор целевой сущности обязателен.", "targetEntityId");

        return new EntityReference(type, id);
    }

    public static EntityReference Restore(string type, Guid id) => new(ExternalEntityType.Restore(type), id);
}
