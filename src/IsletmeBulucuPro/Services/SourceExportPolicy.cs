namespace IsletmeBulucuPro.Services;

public static class SourceExportPolicy
{
    public static bool CanExport(IBusinessSearchService provider) => provider.CanExport;
    public static string Attribution(IBusinessSearchService provider) => provider.Attribution;
}
