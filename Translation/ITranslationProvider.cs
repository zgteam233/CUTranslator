using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace CUTranslator.Translation
{
    public interface ITranslationProvider
    {
        Task<string> TranslateAsync(
            string text,
            CancellationToken cancellationToken
        );

        Task<bool> IsAvailableAsync(
            CancellationToken cancellationToken
        );
    }
}