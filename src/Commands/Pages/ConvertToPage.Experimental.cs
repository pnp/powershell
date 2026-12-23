using PnP.Core.Model.SharePoint;
using PnP.Core.Modernization;
using PnP.Core.Modernization.Cache;
using PnP.Core.Modernization.Publishing;
using PnP.Core.Modernization.Telemetry.Observers;
using PnP.Core.Modernization.Transform;
using PnP.Core.Services;
using PnP.Framework.Utilities;
using System;
using System.IO;
using System.Management.Automation;

namespace PnP.PowerShell.Commands.Pages
{
    public partial class ConvertToClientSidePage
    {
        private void ExecuteCmdletExperimental()
        {
            Identity.Library = this.Library;
            Identity.Folder = this.Folder;
            Identity.BlogPage = this.BlogPage;
            Identity.DelveBlogPage = this.DelveBlogPage;

            if ((this.PublishingPage && this.BlogPage) ||
                (this.PublishingPage && this.DelveBlogPage) ||
                (this.BlogPage && this.DelveBlogPage))
            {
                ThrowTerminatingError(new ErrorRecord(
                    new PSArgumentException("The page is either a blog page, a publishing page or a Delve blog page. Setting PublishingPage, BlogPage and DelveBlogPage to true is not valid."),
                    "InvalidPageTypeCombination",
                    ErrorCategory.InvalidArgument,
                    Identity));
                return;
            }

            if (this.DelveBlogPage)
            {
                ThrowTerminatingError(new ErrorRecord(
                    new PSNotSupportedException("The experimental PnP.Core.Modernization engine does not support Delve blog page conversion."),
                    "DelveBlogPagesNotSupportedByExperimentalEngine",
                    ErrorCategory.NotImplemented,
                    DelveBlogPage));
                return;
            }

            if (ParameterSpecified(nameof(DelveKeepSubTitle)))
            {
                LogWarning("-DelveKeepSubTitle has no effect with -Experimental because Delve blog page conversion is not supported by PnP.Core.Modernization.");
            }

            bool isRootFolder = this.Folder != null && this.Folder.Equals(rootFolder, StringComparison.OrdinalIgnoreCase);

            IListItem page = null;
            if (this.PublishingPage)
            {
                page = Identity.GetCorePage(PnPContext, CacheManager.Instance.GetPublishingPagesLibraryName(PnPContext));
            }
            else if (this.BlogPage)
            {
                Identity.Library = null;
                Identity.Folder = null;
                page = Identity.GetCorePage(PnPContext, CacheManager.Instance.GetBlogListName(PnPContext));
            }
            else if (!isRootFolder)
            {
                page = Identity.GetCorePage(PnPContext, "sitepages");
            }

            if (page == null && !isRootFolder)
            {
                ThrowTerminatingError(new ErrorRecord(
                    new PSArgumentException($"Page '{Identity?.Name}' does not exist"),
                    "PageNotFound",
                    ErrorCategory.ObjectNotFound,
                    Identity));
                return;
            }

            if (this.BlogPage && string.IsNullOrEmpty(this.TargetWebUrl) && TargetConnection == null)
            {
                ThrowTerminatingError(new ErrorRecord(
                    new PSArgumentException("Blog page transformation is only supported when transforming into another site collection. Use -TargetWebUrl or -TargetConnection to specify a modern target site."),
                    "BlogPageRequiresTargetSite",
                    ErrorCategory.InvalidArgument,
                    BlogPage));
                return;
            }

            string webPartMappingFilePath = ResolveFilePath(this.WebPartMappingFile);
            string pageLayoutMappingPath = ResolveFilePath(this.PageLayoutMapping);
            string urlMappingFilePath = ResolveFilePath(this.UrlMappingFile);
            string userMappingFilePath = ResolveFilePath(this.UserMappingFile);
            string termMappingFilePath = ResolveFilePath(this.TermMappingFile);
            string logFolderPath = ResolveFilePath(this.LogFolder);

            PageTransformation webPartMappingModel = null;
            if (string.IsNullOrEmpty(webPartMappingFilePath))
            {
                webPartMappingModel = BasePageTransformator.LoadDefaultWebPartMapping();
                this.LogDebug("Using embedded webpartmapping file. Use Export-PnPPageMapping -BuiltInWebPartMapping -Experimental to export a copy if you want to customize it.");
            }
            else if (!File.Exists(webPartMappingFilePath))
            {
                ThrowTerminatingError(new ErrorRecord(
                    new FileNotFoundException($"Provided webpartmapping file {webPartMappingFilePath} does not exist", webPartMappingFilePath),
                    "WebPartMappingFileNotFound",
                    ErrorCategory.ObjectNotFound,
                    webPartMappingFilePath));
                return;
            }

            if (this.PublishingPage && !string.IsNullOrEmpty(pageLayoutMappingPath) && !File.Exists(pageLayoutMappingPath))
            {
                ThrowTerminatingError(new ErrorRecord(
                    new FileNotFoundException($"Provided pagelayout mapping file {pageLayoutMappingPath} does not exist", pageLayoutMappingPath),
                    "PageLayoutMappingFileNotFound",
                    ErrorCategory.ObjectNotFound,
                    pageLayoutMappingPath));
                return;
            }

            bool crossSiteTransformation = TargetConnection != null || !string.IsNullOrEmpty(TargetWebUrl);

            PnPContext targetContext = null;
            PnPContext clonedTargetContext = null;
            if (TargetConnection != null)
            {
                targetContext = TargetConnection.PnPContext;
                if (targetContext == null)
                {
                    ThrowTerminatingError(new ErrorRecord(
                        new PSArgumentException("The provided -TargetConnection does not have an active SharePoint context.", nameof(TargetConnection)),
                        "InvalidTargetConnection",
                        ErrorCategory.InvalidArgument,
                        TargetConnection));
                    return;
                }
            }
            else if (!string.IsNullOrEmpty(TargetWebUrl))
            {
                if (!Uri.TryCreate(TargetWebUrl, UriKind.Absolute, out var targetUri))
                {
                    ThrowTerminatingError(new ErrorRecord(
                        new PSArgumentException($"The -TargetWebUrl value '{TargetWebUrl}' is not a valid absolute URL.", nameof(TargetWebUrl)),
                        "InvalidTargetWebUrl",
                        ErrorCategory.InvalidArgument,
                        TargetWebUrl));
                    return;
                }

                clonedTargetContext = PnPContext.Clone(targetUri);
                targetContext = clonedTargetContext;
            }

            bool retainClonedTargetContext = clonedTargetContext != null
                && this.LogType == PageTransformatorLogType.SharePoint
                && this.LogSkipFlush;

            try
            {
                PageTransformator pageTransformator = null;
                PublishingPageTransformator publishingPageTransformator = null;

                if (!string.IsNullOrEmpty(webPartMappingFilePath))
                {
                    if (this.PublishingPage)
                    {
                        if (!string.IsNullOrEmpty(pageLayoutMappingPath))
                        {
                            publishingPageTransformator = targetContext == null
                                ? PublishingPageTransformator.CreateInPlace(PnPContext, webPartMappingFilePath, pageLayoutMappingPath)
                                : new PublishingPageTransformator(PnPContext, targetContext, webPartMappingFilePath, pageLayoutMappingPath);
                        }
                        else
                        {
                            publishingPageTransformator = targetContext == null
                                ? PublishingPageTransformator.CreateInPlace(PnPContext, webPartMappingFilePath, null)
                                : new PublishingPageTransformator(PnPContext, targetContext, webPartMappingFilePath, null);
                        }
                    }
                    else
                    {
                        pageTransformator = new PageTransformator(PnPContext, targetContext, webPartMappingFilePath);
                    }
                }
                else
                {
                    if (this.PublishingPage)
                    {
                        if (!string.IsNullOrEmpty(pageLayoutMappingPath))
                        {
                            var pageLayoutManager = new PageLayoutManager();
                            var pageLayoutMappingModel = pageLayoutManager.LoadPageLayoutMappingFile(pageLayoutMappingPath);

                            publishingPageTransformator = targetContext == null
                                ? PublishingPageTransformator.CreateInPlace(PnPContext, webPartMappingModel, pageLayoutMappingModel)
                                : new PublishingPageTransformator(PnPContext, targetContext, webPartMappingModel, pageLayoutMappingModel);
                        }
                        else
                        {
                            publishingPageTransformator = targetContext == null
                                ? PublishingPageTransformator.CreateInPlace(PnPContext, webPartMappingModel, null)
                                : new PublishingPageTransformator(PnPContext, targetContext, webPartMappingModel, null);
                        }
                    }
                    else
                    {
                        pageTransformator = new PageTransformator(PnPContext, targetContext, webPartMappingModel);
                    }
                }

                BasePageTransformator activeTransformator = this.PublishingPage
                    ? (BasePageTransformator)publishingPageTransformator
                    : pageTransformator;

                if (this.LogType == PageTransformatorLogType.File)
                {
                    activeTransformator.RegisterObserver(new MarkdownObserver(
                        folder: logFolderPath,
                        includeVerbose: this.LogVerbose,
                        includeDebugEntries: this.LogVerbose));
                }
                else if (this.LogType == PageTransformatorLogType.SharePoint)
                {
                    activeTransformator.RegisterObserver(new MarkdownToSharePointObserver(
                        (targetContext ?? PnPContext).Web,
                        includeVerbose: this.LogVerbose,
                        includeDebugEntries: this.LogVerbose));
                }
                else if (this.LogType == PageTransformatorLogType.Console)
                {
                    activeTransformator.RegisterObserver(new ConsoleObserver(includeDebugEntries: this.LogVerbose));
                }

                if (this.ClearCache)
                {
                    CacheManager.Instance.ClearAllCaches();
                }

                string serverRelativeClientPageUrl;
                if (this.PublishingPage)
                {
                    var pti = new PublishingPageTransformationInformation(page)
                    {
                        EnableEnterpriseWikiCapabilities = this.EnableEnterpriseWikiCapabilities,
                        Overwrite = this.Overwrite,
                        KeepPageSpecificPermissions = !this.SkipItemLevelPermissionCopyToClientSidePage,
                        PublishCreatedPage = !this.DontPublish,
                        KeepPageCreationModificationInformation = this.KeepPageCreationModificationInformation,
                        PostAsNews = this.PostAsNews,
                        DisablePageComments = this.DisablePageComments,
                        TargetPageName = !string.IsNullOrEmpty(this.PublishingTargetPageName) ? this.PublishingTargetPageName : this.TargetPageName,
                        SkipUrlRewrite = this.SkipUrlRewriting,
                        SkipDefaultUrlRewrite = this.SkipDefaultUrlRewriting,
                        UrlMappingFile = urlMappingFilePath,
                        AddTableListImageAsImageWebPart = this.AddTableListImageAsImageWebPart,
                        SkipUserMapping = this.SkipUserMapping,
                        UserMappingFile = userMappingFilePath,
                        LDAPConnectionString = this.LDAPConnectionString,
                        TargetPageFolder = this.TargetPageFolder,
                        TargetPageFolderOverridesDefaultFolder = this.TargetPageFolderOverridesDefaultFolder,
                        TermMappingFile = termMappingFilePath,
                        SkipTermStoreMapping = this.SkipTermStoreMapping,
                        RemoveEmptySectionsAndColumns = this.RemoveEmptySectionsAndColumns,
                        SkipHiddenWebParts = this.SkipHiddenWebParts,
                        SkipTelemetry = true,
                    };

                    pti.MappingProperties["SummaryLinksToQuickLinks"] = (!SummaryLinksToHtml).ToString().ToLowerInvariant();
                    pti.MappingProperties["UseCommunityScriptEditor"] = UseCommunityScriptEditor.ToString().ToLowerInvariant();

                    try
                    {
                        serverRelativeClientPageUrl = publishingPageTransformator.Transform(pti);
                    }
                    finally
                    {
                        if (this.LogType != PageTransformatorLogType.None && this.LogType != PageTransformatorLogType.Console && !this.LogSkipFlush)
                        {
                            publishingPageTransformator.FlushObservers();
                        }
                    }
                }
                else
                {
                    IFile fileToModernize = null;
                    if (isRootFolder)
                    {
                        if (string.IsNullOrEmpty(Identity?.Name))
                        {
                            ThrowTerminatingError(new ErrorRecord(
                                new PSArgumentException("Specify a page file name in -Identity when -Folder is '<root>'.", nameof(Identity)),
                                "RootFolderRequiresPageName",
                                ErrorCategory.InvalidArgument,
                                Identity));
                            return;
                        }

                        PnPContext.Web.EnsureProperties(p => p.ServerRelativeUrl);
                        var fileServerRelativeUrl = UrlUtility.Combine(PnPContext.Web.ServerRelativeUrl, Identity.Name);
                        fileToModernize = PnPContext.Web.GetFileByServerRelativeUrl(fileServerRelativeUrl, f => f.ServerRelativeUrl, f => f.Name, f => f.UniqueId);
                    }

                    var pti = new PageTransformationInformation(page)
                    {
                        SourceFile = fileToModernize,
                        Overwrite = this.Overwrite,
                        TargetPageTakesSourcePageName = this.TakeSourcePageName,
                        ReplaceHomePageWithDefaultHomePage = this.ReplaceHomePageWithDefault,
                        KeepPageSpecificPermissions = !this.SkipItemLevelPermissionCopyToClientSidePage,
                        CopyPageMetadata = this.CopyPageMetadata,
                        PublishCreatedPage = !this.DontPublish,
                        KeepPageCreationModificationInformation = this.KeepPageCreationModificationInformation,
                        SetAuthorInPageHeader = this.SetAuthorInPageHeader,
                        PostAsNews = this.PostAsNews,
                        DisablePageComments = this.DisablePageComments,
                        TargetPageName = crossSiteTransformation ? this.TargetPageName : "",
                        SkipUrlRewrite = this.SkipUrlRewriting,
                        SkipDefaultUrlRewrite = this.SkipDefaultUrlRewriting,
                        UrlMappingFile = urlMappingFilePath,
                        AddTableListImageAsImageWebPart = this.AddTableListImageAsImageWebPart,
                        SkipUserMapping = this.SkipUserMapping,
                        UserMappingFile = userMappingFilePath,
                        LDAPConnectionString = this.LDAPConnectionString,
                        TargetPageFolder = this.TargetPageFolder,
                        TargetPageFolderOverridesDefaultFolder = this.TargetPageFolderOverridesDefaultFolder,
                        ModernizationCenterInformation = new ModernizationCenterInformation
                        {
                            AddPageAcceptBanner = this.AddPageAcceptBanner
                        },
                        TermMappingFile = termMappingFilePath,
                        SkipTermStoreMapping = this.SkipTermStoreMapping,
                        RemoveEmptySectionsAndColumns = this.RemoveEmptySectionsAndColumns,
                        SkipHiddenWebParts = this.SkipHiddenWebParts,
                        SkipTelemetry = true,
                    };

                    pti.MappingProperties["SummaryLinksToQuickLinks"] = (!SummaryLinksToHtml).ToString().ToLowerInvariant();
                    pti.MappingProperties["UseCommunityScriptEditor"] = UseCommunityScriptEditor.ToString().ToLowerInvariant();

                    try
                    {
                        serverRelativeClientPageUrl = pageTransformator.Transform(pti);
                    }
                    finally
                    {
                        if (this.LogType != PageTransformatorLogType.None && this.LogType != PageTransformatorLogType.Console && !this.LogSkipFlush)
                        {
                            pageTransformator.FlushObservers();
                        }
                    }
                }

                if (!string.IsNullOrEmpty(serverRelativeClientPageUrl))
                {
                    WriteObject(serverRelativeClientPageUrl);
                }
            }
            finally
            {
                // Keep the cloned target context alive only when a SharePoint log observer is deferred for Save-PnPPageConversionLog.
                if (clonedTargetContext != null && !retainClonedTargetContext)
                {
                    clonedTargetContext.Dispose();
                }
            }
        }

        private string ResolveFilePath(string path)
        {
            if (string.IsNullOrEmpty(path) || Path.IsPathRooted(path))
            {
                return path;
            }

            return Path.Combine(SessionState.Path.CurrentFileSystemLocation.Path, path);
        }
    }
}
