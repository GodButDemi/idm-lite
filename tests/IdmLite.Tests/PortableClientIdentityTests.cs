using System.Diagnostics;
using System.Text.Json;
using IdmLite.Browser;
using Xunit;

namespace IdmLite.Tests;

public sealed class PortableClientIdentityTests : IDisposable
{
    private const string Origin = "chrome-extension://abcdefghijklmnopabcdefghijklmnop/";
    private const string Name = "com.idmlite.files.portable";
    private readonly string _folder = Directory.CreateTempSubdirectory("idmLite-test-").FullName;
    private readonly string _home, _app, _runtime, _manifest;
    private readonly string[] _args;

    public PortableClientIdentityTests()
    {
        _home = Path.Combine(_folder, "Örnek kullanıcı", "idmLiteVideo");
        _app = Path.Combine(_folder, "idmLite.exe");
        _runtime = Path.Combine(_home, "runtime", "python.exe");
        _manifest = Path.Combine(_home, "yerel", Name + ".json");
        _args = [_runtime, "-I", "-B", "-X", "utf8", Path.Combine(_home, "yerel", "dosya.py"), Origin];
        foreach (var root in new[] { _home, Path.Combine(_folder, "Video") })
        {
            Directory.CreateDirectory(Path.Combine(root, "runtime"));
            Directory.CreateDirectory(Path.Combine(root, "yerel"));
            foreach (var name in new[] { "runtime/python.exe", "runtime/python314._pth", "runtime/python314.dll",
                         "runtime/python314.zip", "yerel/dosya.cmd", "yerel/dosya.py", "yerel/masaustu.py",
                         "yerel/social.py" })
                File.WriteAllText(Path.Combine(root, name), "pin");
        }
        Directory.CreateDirectory(Path.Combine(_home, "native"));
        File.WriteAllText(Path.Combine(_home, "native", "app.json"), JsonSerializer.Serialize(new { appPath = _app }));
        WriteManifest([Origin]);
    }

    private void WriteManifest(string[] origins) =>
        File.WriteAllText(_manifest, JsonSerializer.Serialize(new
        {
            name = Name, type = "stdio", path = Path.Combine(_home, "yerel", "dosya.cmd"), allowed_origins = origins
        }));

    private bool Accepts() => PortableClientIdentity.Matches(_home, _app, _runtime, _args);

    [Fact]
    public void OnlyTheInstalledIsolatedScriptForTheCurrentDesktopCanConnect()
    {
        Assert.True(Accepts());
        Assert.False(PortableClientIdentity.Matches(_home, _app, Path.Combine(_folder, "python.exe"), _args));
        Assert.False(PortableClientIdentity.Matches(_home, Path.Combine(_home, "idmLite.exe"), _runtime, _args));
        Assert.False(PortableClientIdentity.Matches(_home, _app, _runtime, [.. _args, "extra"]));
        Assert.False(PortableClientIdentity.Matches(_home, _app, _runtime, [_runtime, "-c", "pass"]));
        _args[5] = Path.Combine(_home, "yerel", "native.py");
        Assert.False(Accepts());
    }

    [Fact]
    public void RequiresOneMatchingExtensionAndAValidManifest()
    {
        WriteManifest([Origin, Origin]);
        Assert.False(Accepts());
        WriteManifest([Origin.Replace('a', 'p')]);
        Assert.False(Accepts());
        File.WriteAllText(_manifest, "{}");
        Assert.False(Accepts());
        File.WriteAllText(_manifest, "{");
        Assert.False(Accepts());
    }

    [Theory]
    [InlineData("runtime/python.exe")]
    [InlineData("runtime/python314._pth")]
    [InlineData("yerel/dosya.py")]
    [InlineData("yerel/dosya.cmd")]
    [InlineData("yerel/masaustu.py")]
    [InlineData("yerel/social.py")]
    public void RejectsChangedOrMissingComponent(string name)
    {
        var file = Path.Combine(_home, name);
        File.WriteAllText(file, "bad");
        Assert.False(Accepts());
        File.Delete(file);
        Assert.False(Accepts());
    }

    [Fact]
    public void WindowsReadsTheActualClientCommandLine()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var running = Process.GetCurrentProcess();
        var arguments = PortableClientIdentity.ReadArguments(running.SafeHandle);
        Assert.NotEmpty(arguments);
        Assert.False(PortableClientIdentity.Matches(_home, _app, _runtime, arguments));
    }

    public void Dispose() => Directory.Delete(_folder, true);
}
