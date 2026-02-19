namespace SpecCheckChatGPT.Models;

public sealed class ConstructionMachine
{
    public string Name { get; set; } = string.Empty;

    // Keep these as strings to support units like "6.7L" or "450 hp".
    public string EngineSize { get; set; } = string.Empty;

    public string Power { get; set; } = string.Empty;

    public string FuelType { get; set; } = string.Empty;

    public string Weight { get; set; } = string.Empty;
}
