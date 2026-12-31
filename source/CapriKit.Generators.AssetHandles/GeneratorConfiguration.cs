using System.Runtime.Serialization;

namespace CapriKit.Generators.AssetHandles;

[DataContract]
internal sealed record GeneratorConfiguration
{
    internal GeneratorConfiguration()
    {
        TargetNamespace = string.Empty;
        IncludedExtensions = [];
    }

    public GeneratorConfiguration(string targetNamespace, IReadOnlyList<string> includedExtensions)
    {
        TargetNamespace = targetNamespace;
        IncludedExtensions = includedExtensions;
    }

    [DataMember(Name = "targetNamespace", IsRequired = true)]
    public string TargetNamespace { get; set; }

    [DataMember(Name = "includedExtensions", IsRequired = true)]
    public IEnumerable<string> IncludedExtensions { get; set; }
}
