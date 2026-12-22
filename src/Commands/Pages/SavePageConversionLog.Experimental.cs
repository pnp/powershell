using PnP.Core.Modernization.Cache;

namespace PnP.PowerShell.Commands.Pages
{
    public partial class SavePageConversionLog
    {
        private void ExecuteCmdletExperimental()
        {
            var transformator = CacheManager.Instance.GetLastUsedTransformator();
            transformator?.FlushObservers();
        }
    }
}
