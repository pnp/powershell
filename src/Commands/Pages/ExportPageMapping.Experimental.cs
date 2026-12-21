using PnP.Core.Model.SharePoint;
using PnP.Core.Modernization.Cache;
using PnP.Core.Modernization.Publishing;
using PnP.Core.Modernization.Telemetry.Observers;
using PnP.Core.Modernization.Transform;
using PnP.Core.QueryModel;
using System;
using System.IO;
using System.Management.Automation;

namespace PnP.PowerShell.Commands.Pages
{
    public partial class ExportPageMapping
    {
        private void ExecuteCmdletExperimental()
        {
            string folderToExportTo = SessionState.Path.CurrentFileSystemLocation.Path;
            if (!string.IsNullOrEmpty(this.Folder))
            {
                folderToExportTo = Path.IsPathRooted(this.Folder)
                    ? this.Folder
                    : Path.Combine(folderToExportTo, this.Folder);

                if (!Directory.Exists(folderToExportTo))
                {
                    ThrowTerminatingError(new ErrorRecord(
                        new DirectoryNotFoundException($"Folder '{folderToExportTo}' does not exist"),
                        "ExportFolderNotFound",
                        ErrorCategory.ObjectNotFound,
                        folderToExportTo));
                    return;
                }
            }

            if (this.BuiltInWebPartMapping)
            {
                string fileName = Path.Combine(folderToExportTo, "webpartmapping.xml");

                if (File.Exists(fileName) && !Overwrite)
                {
                    LogWarning($"Skipping the export of the built-in webpart mapping file {fileName} as this already exists. Use the -Overwrite flag to overwrite if needed.");
                }
                else
                {
                    string webpartMappingFileContents = BasePageTransformator.LoadDefaultWebPartMappingFile();
                    File.WriteAllText(fileName, webpartMappingFileContents);
                }
            }

            if (this.BuiltInPageLayoutMapping)
            {
                string fileName = Path.Combine(folderToExportTo, "pagelayoutmapping.xml");

                if (File.Exists(fileName) && !Overwrite)
                {
                    LogWarning($"Skipping the export of the built-in pagelayout mapping file {fileName} as this already exists. Use the -Overwrite flag to overwrite if needed.");
                }
                else
                {
                    string pageLayoutMappingFileContents = PublishingPageTransformator.LoadDefaultPageLayoutMappingFile();
                    File.WriteAllText(fileName, pageLayoutMappingFileContents);
                }
            }

            if (this.CustomPageLayoutMapping)
            {
                PnPContext.Web.EnsureProperties(w => w.AllProperties);
                bool isPublishingWeb = PnPContext.Web.AllProperties.Values.TryGetValue("__PublishingFeatureActivated", out var featureActivated)
                    && featureActivated != null
                    && bool.TryParse(featureActivated.ToString(), out var activated)
                    && activated;

                if (!isPublishingWeb)
                {
                    ThrowTerminatingError(new ErrorRecord(
                        new PSInvalidOperationException("The -CustomPageLayoutMapping parameter only works for publishing sites."),
                        "CustomPageLayoutMappingRequiresPublishingSite",
                        ErrorCategory.InvalidOperation,
                        PnPContext.Uri));
                    return;
                }

                IListItem page = null;
                if (PublishingPage != null)
                {
                    page = PublishingPage.GetCorePage(PnPContext, CacheManager.Instance.GetPublishingPagesLibraryName(PnPContext));
                    if (page == null)
                    {
                        ThrowTerminatingError(new ErrorRecord(
                            new PSArgumentException($"Publishing page '{PublishingPage.Name}' does not exist"),
                            "PublishingPageNotFound",
                            ErrorCategory.ObjectNotFound,
                            PublishingPage));
                        return;
                    }
                }

                PnPContext.Site.EnsureProperties(s => s.Id);
                Guid siteId = PnPContext.Site.Id;

                string fileName = $"custompagelayoutmapping-{siteId}.xml";
                if (page != null)
                {
                    string pageLeafName = null;
                    if (page.Values.TryGetValue("FileLeafRef", out var leafRef) && leafRef != null)
                    {
                        pageLeafName = leafRef.ToString();
                    }
                    else
                    {
                        page.EnsureProperties(p => p.File);
                        page.File?.EnsureProperties(f => f.Name);
                        pageLeafName = page.File?.Name;
                    }

                    if (!string.IsNullOrEmpty(pageLeafName))
                    {
                        var pageBaseName = pageLeafName.ToLowerInvariant().Replace(".aspx", "", StringComparison.OrdinalIgnoreCase);
                        fileName = $"custompagelayoutmapping-{siteId}-{pageBaseName}.xml";
                    }
                }

                string fullPath = Path.Combine(folderToExportTo, fileName);
                if (File.Exists(fullPath) && !Overwrite)
                {
                    LogWarning($"Skipping the export of the custom pagelayout mapping file {fullPath} as this already exists. Use the -Overwrite flag to overwrite if needed.");
                }
                else
                {
                    var analyzer = new PageLayoutAnalyser(PnPContext);

                    if (Logging)
                    {
                        analyzer.RegisterObserver(new ConsoleObserver(false));
                    }

                    if (page != null)
                    {
                        analyzer.AnalysePageLayoutFromPublishingPage(page);
                    }
                    else
                    {
                        analyzer.AnalyseAll(!this.AnalyzeOOBPageLayouts);
                    }

                    analyzer.GenerateMappingFile(folderToExportTo, fileName);
                }
            }
        }
    }
}
