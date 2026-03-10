namespace LinqToMongoDB.Domain.ValueObjects;

public sealed class FieldReference
{
    public string Path { get; }
    public int Depth { get; }

    public FieldReference(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("Field path must not be empty.", nameof(path));

        Path = path;
        Depth = path.Split('.').Length;
    }

    public bool IsValid() => !string.IsNullOrWhiteSpace(Path) && Depth > 0;

    public override string ToString() => Path;

    public override bool Equals(object? obj) =>
        obj is FieldReference other && Path == other.Path;

    public override int GetHashCode() => Path.GetHashCode(StringComparison.Ordinal);
}
