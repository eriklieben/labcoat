using Labcoat;

namespace Labcoat.Tests.Unit;

/// <summary>
/// What a test project depends on through an Aspire AppHost (ProjectReferences.cs, DotnetProjectResources.cs): the
/// ProjectReferences of an Aspire.AppHost.Sdk AppHost, and the AddDotnetProject paths of an Aspire 17 one.
/// </summary>
[TestClass]
public class AspireAppHostReferencesTests
{
    private static string TempDir() => ExplorerTests.ScratchWorkspace.CreateRealTempDirectory("labcoat-apphost-");

    private static string Write(string root, string relative, string content)
    {
        var path = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return path;
    }

    private static string Full(string root, string relative) => Path.GetFullPath(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)));

    // ------------------------------------------------------------------ AddDotnetProject calls

    [TestMethod]
    public void Paths_come_from_string_literal_arguments()
    {
        const string source = """
            var builder = DistributedApplication.CreateBuilder(args);
            var api = builder.AddDotnetProject("api", "../Api/Api.csproj").WithExternalHttpEndpoints();
            builder.AddDotnetProject( "web" , @"..\Web" , o => o.LaunchProfileName = "https")
                .WithReference(api);
            builder.AddDotnetProject(path: "../Worker/Worker.fsproj", name: "worker");
            builder.AddDotnetProject(Name("q"), "../Q/Q.csproj");
            builder.AddDotnetProject("quoted", @"..\Odd ""name""\X.csproj");
            builder.AddDotnetProject("escaped", "..\\Esc\\Esc.csproj");
            builder.AddDotnetProject("variable", apiPath);
            builder.AddDotnetProject("interpolated", $"../{name}/{name}.csproj");
            builder.AddDotnetProjectForPolyglot("ignored", "../P/P.csproj", options);
            // builder.AddDotnetProject is mentioned in a comment without a call
            """;

        CollectionAssert.AreEqual(
            new[] { "../Api/Api.csproj", @"..\Web", "../Worker/Worker.fsproj", "../Q/Q.csproj", @"..\Odd ""name""\X.csproj", @"..\Esc\Esc.csproj" },
            DotnetProjectResources.Paths(source).ToArray());
    }

    [TestMethod]
    public void Paths_resolve_from_the_apphost_folder_to_project_files()
    {
        var root = TempDir();
        try
        {
            Write(root, "Api/Api.csproj", "<Project />");
            Write(root, "Web/Web.csproj", "<Project />");
            Write(root, "Two/A.csproj", "<Project />");
            Write(root, "Two/B.csproj", "<Project />");
            Write(root, "Script.cs", "// a file-based app");
            Write(root, "AppHost/AppHost.cs", """
                builder.AddDotnetProject("api", "../Api/Api.csproj");
                builder.AddDotnetProject("web", "../Web");
                builder.AddDotnetProject("again", "..\\Api\\Api.csproj");
                builder.AddDotnetProject("two", "../Two");
                builder.AddDotnetProject("script", "../Script.cs");
                builder.AddDotnetProject("missing", "../Missing");
                """);
            Write(root, "AppHost/Extensions/More.cs", """builder.AddDotnetProject("worker", "../Worker/Worker.csproj");""");
            Write(root, "AppHost/obj/Generated.cs", """builder.AddDotnetProject("generated", "../Gen/Gen.csproj");""");

            CollectionAssert.AreEquivalent(
                new[] { Full(root, "Api/Api.csproj"), Full(root, "Web/Web.csproj"), Full(root, "Worker/Worker.csproj") },
                DotnetProjectResources.Of(Path.Combine(root, "AppHost")));
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    // ------------------------------------------------------------------ the two kinds of AppHost

    [TestMethod]
    public void An_aspire_17_apphost_adds_its_dotnet_projects_and_keeps_its_references_as_assemblies()
    {
        var root = TempDir();
        try
        {
            Write(root, "Api/Api.csproj", "<Project />");
            Write(root, "Lib/Lib.csproj", "<Project />");
            Write(root, "Old/Old.csproj", "<Project />");
            var appHost = Write(root, "AppHost/AppHost.csproj", """
                <Project Sdk="Microsoft.NET.Sdk">
                  <ItemGroup>
                    <PackageReference Include="Aspire.Hosting.AppHost" />
                    <PackageReference Include="Aspire.Hosting.Dotnet" />
                    <ProjectReference Include="..\Lib\Lib.csproj" />
                    <ProjectReference Include="..\Old\Old.csproj" IsAspireProjectResource="true" />
                  </ItemGroup>
                </Project>
                """);
            Write(root, "AppHost/AppHost.cs", """builder.AddDotnetProject("api", "../Api/Api.csproj");""");

            CollectionAssert.AreEquivalent(new[] { Full(root, "Lib/Lib.csproj"), Full(root, "Old/Old.csproj"), Full(root, "Api/Api.csproj") },
                ProjectReferences.Of(appHost, assembliesOnly: false));
            // Only Lib's assembly ends up in the AppHost (and so in a test project referencing it).
            CollectionAssert.AreEqual(new[] { Full(root, "Lib/Lib.csproj") }, ProjectReferences.Of(appHost, assembliesOnly: true));
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [TestMethod]
    public void An_apphost_sdk_project_treats_its_references_as_resources()
    {
        var root = TempDir();
        try
        {
            Write(root, "Api/Api.csproj", "<Project />");
            Write(root, "Lib/Lib.csproj", "<Project />");
            Write(root, "Web/Web.csproj", "<Project />");
            var appHost = Write(root, "AppHost/AppHost.csproj", """
                <Project Sdk="Aspire.AppHost.Sdk/13.6.5">
                  <ItemGroup>
                    <ProjectReference Include="..\Api\Api.csproj" />
                    <ProjectReference Include="..\Lib\Lib.csproj" IsAspireProjectResource="false" />
                  </ItemGroup>
                </Project>
                """);
            Write(root, "AppHost/AppHost.cs", """builder.AddDotnetProject("web", "../Web");""");

            CollectionAssert.AreEquivalent(new[] { Full(root, "Api/Api.csproj"), Full(root, "Lib/Lib.csproj"), Full(root, "Web/Web.csproj") },
                ProjectReferences.Of(appHost, assembliesOnly: false));
            CollectionAssert.AreEqual(new[] { Full(root, "Lib/Lib.csproj") }, ProjectReferences.Of(appHost, assembliesOnly: true));
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [TestMethod]
    public void A_project_that_is_no_apphost_is_not_searched_for_dotnet_projects()
    {
        var root = TempDir();
        try
        {
            Write(root, "Api/Api.csproj", "<Project />");
            var tests = Write(root, "Tests/Tests.csproj", """<Project Sdk="Microsoft.NET.Sdk"><ItemGroup><PackageReference Include="Aspire.Hosting.Testing" /></ItemGroup></Project>""");
            Write(root, "Tests/Helpers.cs", """builder.AddDotnetProject("api", "../Api/Api.csproj");""");

            Assert.IsEmpty(ProjectReferences.Of(tests, assembliesOnly: false));
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [TestMethod]
    public void A_test_project_watches_the_folders_of_the_projects_its_apphost_runs()
    {
        var root = TempDir();
        try
        {
            Write(root, "Api/Api.csproj", "<Project />");
            var appHost = Write(root, "AppHost/AppHost.csproj", """<Project Sdk="Microsoft.NET.Sdk"><ItemGroup><PackageReference Include="Aspire.Hosting.AppHost" /></ItemGroup></Project>""");
            Write(root, "AppHost/AppHost.cs", """builder.AddDotnetProject("api", "../Api/Api.csproj");""");
            var direct = new System.Text.Json.Nodes.JsonArray(new System.Text.Json.Nodes.JsonObject { ["FullPath"] = appHost });

            CollectionAssert.AreEquivalent(new[] { Full(root, "AppHost"), Full(root, "Api") }, ProjectReferences.ClosureDirs(direct));
        }
        finally { Directory.Delete(root, recursive: true); }
    }
}
