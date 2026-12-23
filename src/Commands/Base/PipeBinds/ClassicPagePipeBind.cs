using Microsoft.SharePoint.Client;
using PnP.Core;
using PnP.Core.Model.SharePoint;
using PnP.Core.QueryModel;
using PnP.Core.Services;
using PnP.Framework.Utilities;
using PnP.PowerShell.Commands.Pages;
using System;
using System.Globalization;
using System.Linq;
using System.Management.Automation;

namespace PnP.PowerShell.Commands.Base.PipeBinds
{
    public sealed class ClassicPagePipeBind
    {
        private const string CAMLQueryByExtensionAndName = @"
                <View Scope='Recursive'>
                  <Query>
                    <Where>
                      <Eq>
                        <FieldRef Name='FileLeafRef'/>
                        <Value Type='text'>{0}</Value>
                      </Eq>
                    </Where>
                  </Query>
                </View>";

        private const string CAMLQueryForBlogByTitle = @"
                <View Scope='Recursive'>
                  <Query>
                    <Where>
                      <BeginsWith>
                        <FieldRef Name='Title'/>
                        <Value Type='text'>{0}</Value>
                      </BeginsWith>
                    </Where>
                  </Query>
                </View>";

        private ListItem pageListItem;
        private readonly IListItem corePageListItem;
        private string name;

        public ClassicPagePipeBind(ListItem pageListItem)
        {
            this.pageListItem = pageListItem;
            this.corePageListItem = null;
            this.name = null;
        }

        public ClassicPagePipeBind(IListItem pageListItem)
        {
            this.corePageListItem = pageListItem;
            this.pageListItem = null;
            this.name = null;
        }

        public ClassicPagePipeBind(string name)
        {
            this.name = name;
            this.pageListItem = null;
            this.corePageListItem = null;
        }

        public ListItem PageListItem => this.pageListItem;

        public IListItem CorePageListItem => this.corePageListItem;

        public string Name => this.name;

        public string Library { get; set; }

        public string Folder { get; set; }

        public bool BlogPage { get; set; }

        public bool DelveBlogPage { get; set; }

        internal ListItem GetPage(Web web, string listToLoad)
        {
            if (this.corePageListItem != null)
            {
                throw new PSArgumentException("The page item passed in is a PnP Core SDK item. Add -Experimental to run with the experimental PnP.Core.Modernization engine.");
            }
            bool loadViaId = false;
            int idToLoad = -1;

            // Check what we got via the pagepipebind constructor and prep for getting the page
            if (!string.IsNullOrEmpty(this.name))
            {
                if (int.TryParse(this.Name, out int pageId))
                {
                    idToLoad = pageId;
                    loadViaId = true;
                }
                else
                {
                    if (!this.BlogPage && !this.DelveBlogPage)
                    {
                        this.name = PageUtilities.EnsureCorrectPageName(this.name);
                    }
                    this.pageListItem = null;
                }
            }
            else if (this.pageListItem != null)
            {
                if (this.pageListItem != null)
                {
                    if (this.BlogPage || this.DelveBlogPage)
                    {
                        this.name = this.pageListItem.FieldValues["Title"].ToString();
                    }
                    else
                    {
                        this.name = this.pageListItem.FieldValues["FileLeafRef"].ToString();
                    }
                }
            }

            if (!string.IsNullOrEmpty(this.Library))
            {
                listToLoad = this.Library;
            }

            // Blogs live in a list, not in a library
            if (this.BlogPage && !listToLoad.StartsWith("lists/", StringComparison.InvariantCultureIgnoreCase))
            {
                listToLoad = $"lists/{listToLoad}";
            }

            web.EnsureProperty(w => w.ServerRelativeUrl);
            var listServerRelativeUrl = UrlUtility.Combine(web.ServerRelativeUrl, listToLoad);

            List libraryContainingPage = null;

            libraryContainingPage = web.GetList(listServerRelativeUrl);

            if (libraryContainingPage != null)
            {
                if (loadViaId)
                {
                    var page = libraryContainingPage.GetItemById(idToLoad);
                    web.Context.Load(page);
                    web.Context.ExecuteQueryRetry();
                    return page;
                }
                else
                {
                    CamlQuery query = null;
                    if (!string.IsNullOrEmpty(this.name))
                    {
                        if (this.BlogPage || this.DelveBlogPage)
                        {
                            query = new CamlQuery
                            {
                                ViewXml = string.Format(CAMLQueryForBlogByTitle, System.Text.Encodings.Web.HtmlEncoder.Default.Encode(this.name))
                            };
                        }
                        else
                        {
                            query = new CamlQuery
                            {
                                ViewXml = string.Format(CAMLQueryByExtensionAndName, System.Text.Encodings.Web.HtmlEncoder.Default.Encode(this.name))
                            };
                        }

                        if (!string.IsNullOrEmpty(this.Folder))
                        {
                            libraryContainingPage.EnsureProperty(p => p.RootFolder);
                            query.FolderServerRelativeUrl = $"{libraryContainingPage.RootFolder.ServerRelativeUrl}/{Folder}";
                        }

                        var page = libraryContainingPage.GetItems(query);
                        web.Context.Load(page);
                        web.Context.ExecuteQueryRetry();

                        if (page.Count >= 1)
                        {
                            // Return the first match
                            return page[0];
                        }
                    }
                }
            }

            return null;
        }

        internal IListItem GetCorePage(PnPContext context, string listToLoad)
        {
            if (this.corePageListItem != null)
            {
                return this.corePageListItem;
            }

            bool loadViaId = false;
            int idToLoad = -1;
            string pageName = null;

            if (!string.IsNullOrEmpty(this.name))
            {
                if (int.TryParse(this.name, NumberStyles.Integer, CultureInfo.InvariantCulture, out int pageId))
                {
                    idToLoad = pageId;
                    loadViaId = true;
                }
                else
                {
                    pageName = (!this.BlogPage && !this.DelveBlogPage)
                        ? PageUtilities.EnsureCorrectPageName(this.name)
                        : this.name;
                    this.name = pageName;
                }
            }
            else if (this.pageListItem != null)
            {
                try
                {
                    if (this.pageListItem.Id > 0)
                    {
                        idToLoad = this.pageListItem.Id;
                        loadViaId = true;
                    }
                }
                catch (PropertyOrFieldNotInitializedException)
                {
                    // Fall back to FieldValues lookup below.
                }

                string fieldKey = (this.BlogPage || this.DelveBlogPage) ? "Title" : "FileLeafRef";
                if (this.pageListItem.FieldValues != null &&
                    this.pageListItem.FieldValues.TryGetValue(fieldKey, out object fieldValue) &&
                    fieldValue != null)
                {
                    pageName = fieldValue.ToString();
                    this.name = pageName;
                }
            }

            if (!string.IsNullOrEmpty(this.Library))
            {
                listToLoad = this.Library;
            }

            if (this.BlogPage && !listToLoad.StartsWith("lists/", StringComparison.OrdinalIgnoreCase))
            {
                listToLoad = $"lists/{listToLoad}";
            }

            context.Web.EnsureProperties(w => w.ServerRelativeUrl);
            var listServerRelativeUrl = UrlUtility.Combine(context.Web.ServerRelativeUrl, listToLoad);

            IList libraryContainingPage;
            try
            {
                libraryContainingPage = context.Web.Lists.GetByServerRelativeUrl(listServerRelativeUrl, l => l.Id, l => l.RootFolder);
            }
            catch (ServiceException ex) when (IsNotFound(ex))
            {
                return null;
            }

            if (libraryContainingPage == null)
            {
                return null;
            }

            if (loadViaId)
            {
                try
                {
                    return libraryContainingPage.Items.GetById(idToLoad, item => item.All);
                }
                catch (ServiceException ex) when (IsNotFound(ex))
                {
                    return null;
                }
            }

            if (!string.IsNullOrEmpty(pageName))
            {
                var query = new CamlQueryOptions
                {
                    ViewXml = string.Format(
                        CultureInfo.InvariantCulture,
                        (this.BlogPage || this.DelveBlogPage) ? CAMLQueryForBlogByTitle : CAMLQueryByExtensionAndName,
                        System.Text.Encodings.Web.HtmlEncoder.Default.Encode(pageName))
                };

                if (!string.IsNullOrEmpty(this.Folder))
                {
                    libraryContainingPage.EnsureProperties(p => p.RootFolder);
                    query.FolderServerRelativeUrl = $"{libraryContainingPage.RootFolder.ServerRelativeUrl.TrimEnd('/')}/{this.Folder.TrimStart('/')}";
                }

                // Core collections are cumulative across queries on the same list instance.
                libraryContainingPage.Items.Clear();
                libraryContainingPage.LoadItemsByCamlQuery(query);
                return libraryContainingPage.Items.AsRequested().FirstOrDefault();
            }

            return null;
        }

        private static bool IsNotFound(ServiceException ex)
        {
            if (ex.Error is SharePointRestError spError)
            {
                return spError.HttpResponseCode == 404 || spError.ServerErrorCode == -2147024894;
            }
            return false;
        }
    }
}