namespace IcebergSharp.Catalog.Rest;

public sealed class RestTable(
    TableIdentifier identifier,
    TableMetadata metadata,
    string? metadataLocation,
    IReadOnlyDictionary<string, string>? config)
{
    public TableIdentifier Identifier { get; } = identifier ?? throw new ArgumentNullException(nameof(identifier));

    public TableMetadata Metadata { get; } = metadata ?? throw new ArgumentNullException(nameof(metadata));

    public string? MetadataLocation { get; } = metadataLocation;

    public IReadOnlyDictionary<string, string> Config { get; } = new Dictionary<string, string>(config ?? new Dictionary<string, string>(0, StringComparer.Ordinal), StringComparer.Ordinal);
}
