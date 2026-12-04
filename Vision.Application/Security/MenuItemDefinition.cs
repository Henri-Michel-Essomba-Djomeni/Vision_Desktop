namespace Vision.Application.Security;

public sealed record MenuItemDefinition(string Key, string Label, string IconKey, Permission? RequiredPermission = null);
