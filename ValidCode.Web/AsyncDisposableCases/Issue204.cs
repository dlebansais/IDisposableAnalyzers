namespace ValidCode.Web.AsyncDisposableCases;

using System;
using System.IO;
using System.Threading.Tasks;

class Issue204
{
    public async ValueTask M()
    {
        var c = new C();
        await using (c.ConfigureAwait(false))
        {
            _ = c.GetHashCode();
        }
    }

    public sealed class C : IAsyncDisposable
    {
        private readonly IAsyncDisposable disposable = File.OpenRead(string.Empty);

        public async ValueTask DisposeAsync()
        {
            await this.disposable.DisposeAsync().ConfigureAwait(false);
        }
    }
}
