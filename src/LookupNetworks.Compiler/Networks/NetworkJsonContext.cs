using System.Text.Json;
using System.Text.Json.Serialization;

namespace LookupNetworks.Compiler.Networks;

// Native AOT cannot generate serialization code at run time, so the compiler writes it.
[JsonSourceGenerationOptions(JsonSerializerDefaults.Strict, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(LookupNetwork))]
internal sealed partial class NetworkJsonContext : JsonSerializerContext;
