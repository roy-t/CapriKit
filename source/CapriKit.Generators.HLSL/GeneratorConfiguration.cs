using System.Runtime.Serialization;

namespace CapriKit.Generators.HLSL;

[DataContract]
internal sealed record GeneratorConfiguration
{
    internal GeneratorConfiguration()
    {
        TargetNamespace = string.Empty;
    }

    public GeneratorConfiguration(string targetNamespace)
    {
        TargetNamespace = targetNamespace;
    }

    [DataMember(Name = "targetNamespace", IsRequired = true)]
    public string TargetNamespace { get; set; }
}
