using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using Claims.Api.IntegrationTests.Infrastructure;

namespace Claims.Api.IntegrationTests.Api;

/// <summary>
/// contracts/openapi.json is the committed API contract the frontend generates its types from. This test fails
/// when the running API no longer matches it. To accept a change:
///   UPDATE_CONTRACT=1 dotnet test --filter OpenApiContract   then   cd frontend &amp;&amp; npm run gen:api
/// </summary>
[Collection(PostgresDatabase.Name)]
public class OpenApiContractTests(PostgresFixture fixture)
{
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    [Fact]
    public async Task The_api_matches_the_committed_contract()
    {
        var live = await fixture.Api.CreateClient().GetStringAsync("/openapi/v1.json");
        var actual = Normalise(live);
        var path = Path.Combine(FindRepoRoot(), "contracts", "openapi.json");

        if (Environment.GetEnvironmentVariable("UPDATE_CONTRACT") == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, actual);
            return;
        }

        Assert.True(File.Exists(path), "contracts/openapi.json is missing. Run with UPDATE_CONTRACT=1 to create it.");
        var committed = Normalise(await File.ReadAllTextAsync(path));
        Assert.True(committed == actual,
            "The API no longer matches contracts/openapi.json. If the change is intended, run with UPDATE_CONTRACT=1, " +
            "then regenerate frontend types (npm run gen:api) and commit both.");
    }

    // Server URLs depend on the host; everything else is the contract.
    private static string Normalise(string json)
    {
        var node = JsonNode.Parse(json)!.AsObject();
        node.Remove("servers");
        return node.ToJsonString(Indented).ReplaceLineEndings("\n") + "\n";
    }

    // Starts from this source file (not the build output), so it works with any --output/--artifacts-path.
    private static string FindRepoRoot([CallerFilePath] string sourceFile = "")
    {
        for (var dir = new DirectoryInfo(Path.GetDirectoryName(sourceFile)!); dir is not null; dir = dir.Parent)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "backend")) && Directory.Exists(Path.Combine(dir.FullName, "frontend")))
            {
                return dir.FullName;
            }
        }
        throw new InvalidOperationException("Repository root not found.");
    }
}
