namespace PhotoCollageScreensaver.Collage
{
    // Only the WPF-facing shell is replaced; retriever and repository logic are linked unchanged.
    public interface ICollageView { bool IsPortrait { get; } }
    public sealed class FakeView(bool portrait) : ICollageView { public bool IsPortrait => portrait; }
    public sealed class CollageImage : IDisposable
    {
        public static int Created;
        public static int Disposed;
        public bool IsPortrait { get; private set; }
        public static CollageImage Create(string path, Presenters.CollagePresenter presenter, ICollageView view)
        {
            Created++;
            return new CollageImage { IsPortrait = path.Contains("portrait", StringComparison.Ordinal) };
        }
        public void Dispose() => Disposed++;
    }
}
namespace PhotoCollageScreensaver.Collage.Presenters
{
    public sealed class CollagePresenter { }
}
