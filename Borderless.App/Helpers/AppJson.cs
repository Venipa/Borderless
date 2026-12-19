using System.Text.Json.Serialization;
using Borderless.App.Models;
using Borderless.App.Services;
using Borderless.App.Services.Migrations;

namespace Borderless.App.Helpers;

/// <summary>
/// Source-generated JSON for on-disk app state (indented camelCase). Reflection-based JSON is unavailable under NativeAOT.
/// </summary>
[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(List<ProcessRule>))]
[JsonSerializable(typeof(AppSettings))]
[JsonSerializable(typeof(AppMigrationState))]
[JsonSerializable(typeof(List<LoweredAudioEntry>))]
[JsonSerializable(typeof(FrontState))]
internal sealed partial class AppJson : JsonSerializerContext;
