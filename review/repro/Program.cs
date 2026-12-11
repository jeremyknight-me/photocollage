using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using PhotoCollageScreensaver;
using PhotoCollageScreensaver.Collage;
using PhotoCollageScreensaver.Collage.Presenters;
using PhotoCollageScreensaver.Logging;
using PhotoCollageScreensaver.Photos;
using PhotoCollageScreensaver.Photos.InMemory;

var scratch = Path.Combine(Path.GetTempPath(), "photocollage-review-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(scratch);
try
{
    var configPath = Path.Combine(scratch, "photo-collage.config");
    foreach (var root in new[] { "Configuration", "ScreensaverConfiguration", "CollageSettings" })
    {
        File.WriteAllText(configPath, $"<?xml version=\"1.0\"?><{root}><MaximumSize>777</MaximumSize></{root}>");
        var repo = new FileSystemSettingsRepository(scratch);
        Console.WriteLine($"XML root={root}; loaded MaximumSize={repo.Current.MaximumSize}; expected=777");
    }

    File.WriteAllText(configPath, "<?xml version=\"1.0\"?><!DOCTYPE CollageSettings [<!ENTITY a 'expanded-marker'>]><CollageSettings><Directory>&a;</Directory></CollageSettings>");
    Console.WriteLine("Internal XML entity result: " + new FileSystemSettingsRepository(scratch).Current.Directory);
    var entityFile = Path.Combine(scratch, "entity-marker.txt");
    File.WriteAllText(entityFile, "external-marker");
    File.WriteAllText(configPath, $"<?xml version=\"1.0\"?><!DOCTYPE CollageSettings [<!ENTITY a SYSTEM '{new Uri(entityFile).AbsoluteUri}'>]><CollageSettings><Directory>&a;</Directory></CollageSettings>");
    Console.WriteLine("External XML entity marker resolved: " + (new FileSystemSettingsRepository(scratch).Current.Directory == "external-marker"));

    File.WriteAllText(configPath, """{"Directory":null,"Speed":0,"MaximumSize":-1,"NumberOfPhotos":2147483647,"Opacity":2,"PhotoBorderType":999,"MaximumRotation":-1}""");
    var invalidRepo = new FileSystemSettingsRepository(scratch);
    Console.WriteLine("Invalid but syntactically valid settings: " + JsonSerializer.Serialize(invalidRepo.Current));

    var fakeRepo = new FakeSettingsRepository(scratch);
    foreach (var name in new[] { "A.jpg", "B.jpg", "C.jpg", "D.jpg" })
        File.WriteAllText(Path.Combine(scratch, name), "");
    var ordered = new InMemoryOrderedPhotoPathRepository(fakeRepo);
    ordered.LoadPaths(new[] { "A.jpg", "B.jpg", "C.jpg" });
    Console.WriteLine("Ordered sequence (9 reads): " + string.Join(",", Enumerable.Range(0, 9).Select(_ => Path.GetFileName(ordered.GetNextPath()))));

    ordered = new InMemoryOrderedPhotoPathRepository(fakeRepo);
    ordered.LoadPaths(new[] { "A.jpg", "B.jpg", "C.jpg" });
    ordered.GetNextPath();
    ordered.LoadPaths(new[] { "D.jpg" });
    Console.WriteLine("Reload after displaying A, then loading only D (3 reads): " + string.Join(",", Enumerable.Range(0, 3).Select(_ => Path.GetFileName(ordered.GetNextPath()))));

    var retriever = new MatchedImageRetriever(new RepeatingPaths());
    for (var i = 0; i < 100; i++)
        retriever.GetNextImage(new FakeView(false), new CollagePresenter());
    var skipped = (Queue<string>)typeof(MatchedImageRetriever).GetField("_skippedPortraitPaths", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(retriever)!;
    Console.WriteLine($"100 landscape requests with portrait-only input: skippedPortraits={skipped.Count}; created={CollageImage.Created}; rejected/disposed={CollageImage.Disposed}");

    File.WriteAllText(Path.Combine(scratch, "logs"), "block logging directory creation");
    try { new TextLogger(scratch, fakeRepo).Log(new Exception("original failure")); }
    catch (Exception ex) { Console.WriteLine($"Logger with unavailable log directory throws {ex.GetType().Name}"); }

    foreach (var arg in new[] { "", "s", " ", "/s", "/c:123" })
    {
        try { Console.WriteLine($"Argument {JsonSerializer.Serialize(arg)} => {arg.ToLower().Trim()[..2]}"); }
        catch (Exception ex) { Console.WriteLine($"Argument {JsonSerializer.Serialize(arg)} => {ex.GetType().Name}"); }
    }

    var input = Enumerable.Range(0, 100_000).Select(x => x.ToString()).ToArray();
    for (var i = 0; i < 3; i++) { Sort(input); Shuffle(input); }
    Measure("OrderBy(Random.Next), 100k paths, 10 iterations", () => Sort(input));
    Measure("Array clone + Random.Shared.Shuffle, 100k paths, 10 iterations", () => Shuffle(input));
}
finally { Directory.Delete(scratch, true); }

static string[] Sort(string[] input) => input.OrderBy(_ => Random.Shared.Next()).ToArray();
static string[] Shuffle(string[] input)
{
    var copy = (string[])input.Clone();
    Random.Shared.Shuffle(copy);
    return copy;
}
static void Measure(string label, Func<string[]> action)
{
    GC.Collect();
    var before = GC.GetAllocatedBytesForCurrentThread();
    var sw = Stopwatch.StartNew();
    for (var i = 0; i < 10; i++) GC.KeepAlive(action());
    sw.Stop();
    Console.WriteLine($"{label}: {sw.Elapsed.TotalMilliseconds:F2} ms; {GC.GetAllocatedBytesForCurrentThread() - before:N0} allocated bytes");
}
sealed class FakeSettingsRepository(string directory) : ISettingsRepository
{
    public CollageSettings Current { get; } = new() { Directory = directory };
    public void Load() { }
    public void Save() { }
}
sealed class RepeatingPaths : IPhotoPathRepository
{
    public bool HasPhotos => true;
    public string GetNextPath() => "portrait.jpg";
    public void LoadPaths(IEnumerable<string> paths) { }
}
