using Attractions.Data;

namespace Attractions.Tests;

[CollectionDefinition("InMemoryState", DisableParallelization = true)]
public class InMemoryStateCollection
{
}

[Collection("InMemoryState")]
public abstract class IsolatedStateTestBase : IDisposable
{
    protected string TempDataDirectory { get; }

    protected IsolatedStateTestBase()
    {
        TempDataDirectory = Path.Combine(
            Path.GetTempPath(),
            "AttractionsTests_" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(TempDataDirectory);
        JsonFeatureStore.SetCustomDataDirectory(TempDataDirectory);
        InMemoryData.Reset();
        InMemoryData.Features = JsonFeatureStore.CreateDefaultFeatures();
    }

    protected void SeedFullCatalog()
    {
        InMemoryData.Reset();
        DataSeeder.Seed();
    }

    public void Dispose()
    {
        InMemoryData.Reset();
        JsonFeatureStore.SetCustomDataDirectory(null);

        try
        {
            if (Directory.Exists(TempDataDirectory))
            {
                Directory.Delete(TempDataDirectory, recursive: true);
            }
        }
        catch (IOException)
        {
            // Ignoruj ewentualne blokady plików tymczasowych systemu operacyjnego.
        }
    }
}
