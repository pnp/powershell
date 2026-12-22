---
uid: pnp.powershell.articles.experimental-modernization
title: The experimental PnP.Core.Modernization engine
description: What changes when page modernization cmdlets run with -Experimental, the SharePoint Online requirement, and differences from PnP Framework.
---

# The experimental PnP.Core.Modernization engine

The page modernization cmdlets run on the modernization engine of PnP Framework by default. Add `-Experimental` and they run on `PnP.Core.Modernization` instead, the modernization engine built on the PnP Core SDK. It is a preview, so compare the converted modern pages and mapping files with the result of PnP Framework before relying on it in production.

```powershell
ConvertTo-PnPPage -Identity "somepage.aspx" -Overwrite -Experimental
Export-PnPPageMapping -BuiltInWebPartMapping -Folder .\mappings -Experimental
Save-PnPPageConversionLog -Experimental
```

`-Experimental` is available on `ConvertTo-PnPPage`, `Export-PnPPageMapping`, and `Save-PnPPageConversionLog`.

## SharePoint Online only

`PnP.Core.Modernization` supports SharePoint Online sources and destinations only. For on-premises SharePoint sources, run the cmdlets without `-Experimental` to use PnP Framework.

## Differences from PnP Framework

**Delve blog pages are not supported.** `-DelveBlogPage` is rejected when `-Experimental` is specified, and `-DelveKeepSubTitle` has no effect.

**Separate conversion log caches.** `PnP.Core.Modernization` and PnP Framework maintain separate caches for the last-used transformator. When you run `ConvertTo-PnPPage -Experimental -LogSkipFlush`, flush the log with `Save-PnPPageConversionLog -Experimental`.

**Relative paths resolve from PowerShell's current location.** Mapping files and log/export folders supplied as relative paths are resolved against PowerShell's current filesystem location rather than the process working directory.
