using DirectoryService.Domain.DepartmentLocations;
using DirectoryService.Domain.shared;

namespace DirectoryService.Domain.Locations;

public sealed class Location : ISoftDeletable
{
    private Location() { }
    private Location(
        LocationId id,
        LocationName name,
        Address address)
    {
        Id = id;
        Name = name;
        Address = address;
    }
    public LocationId Id { get; private set; } = null!;
    public LocationName Name { get; private set; } = null!;
    public Address Address { get; private set; } = null!;
    public DateTime CreatedAt { get; private set; }
    public DateTime? DeletedAt { get; private set; }
    public bool IsDeleted => DeletedAt.HasValue;

    public void SoftDelete()
    {
        DeletedAt ??= DateTime.UtcNow;
    }

    public void Restore()
    {
        DeletedAt = null;
    }

    private readonly List<DepartmentLocation> _departmentLocations = [];
    public IReadOnlyList<DepartmentLocation> DepartmentLocations => _departmentLocations;

    public static Location Create(
        LocationName name, 
        Address address)
    {

        Location newObject = new(new LocationId(Guid.CreateVersion7()), name, address)
        {
            CreatedAt = DateTime.UtcNow
        };

        return newObject;
    }

    /// <summary>
    /// изменить
    /// </summary>
    /// <param name="name"></param>
    /// <param name="address"></param>
    /// <returns>true, если были изменения</returns>
    public bool Update(
        LocationName? name, 
        Address? address)
    {
        bool result = false;
        if (name != null && Name != name)
        {
            Name = name;
            result = true;
        }
        if (address != null && Address != address)
        {
            Address = address;
            result = true;
        }

        return result;
    }
}
