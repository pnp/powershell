---
external help file: PnP.PowerShell.dll-Help.xml
online version: https://pnp.github.io/powershell/cmdlets/Save-PnPPageConversionLog.html
tags: Available in the current Nightly Release only.
schema: 2.0.0
applicable: SharePoint Online
title: Save-PnPPageConversionLog
Module Name: PnP.PowerShell
---
  
# Save-PnPPageConversionLog

## SYNOPSIS
Persists the current client side page conversion log data to the loggers linked to the last used page transformation run. Needs to be used in conjunction with the -LogSkipFlush flag on the ConvertTo-PnPPage cmdlet.

## SYNTAX 

```powershell
Save-PnPPageConversionLog [-Experimental] [-Connection <PnPConnection>]
```

## EXAMPLES

### EXAMPLE 1
```powershell
Save-PnPPageConversionLog
```

Persists the current client side page conversion log data to the loggers linked to the last used page transformation run. Needs to be used in conjunction with the -LogSkipFlush flag on the ConvertTo-PnPPage cmdlet.

## PARAMETERS

### -Experimental
Flushes the conversion logs from the experimental PnP.Core.Modernization engine instead of PnP Framework. Use this when `ConvertTo-PnPPage` was run with `-Experimental` and `-LogSkipFlush`. See [The experimental PnP.Core.Modernization engine](https://pnp.github.io/powershell/articles/experimental-modernization.html).

```yaml
Type: SwitchParameter
Parameter Sets: (All)

Required: False
Position: Named
Accept pipeline input: False
```

### -Connection
Optional connection to be used by the cmdlet. Retrieve the value for this parameter by either specifying -ReturnConnection on Connect-PnPOnline or by executing Get-PnPConnection.

```yaml
Type: PnPConnection
Parameter Sets: (All)

Required: False
Position: Named
Accept pipeline input: False
```

## RELATED LINKS

[Microsoft 365 Patterns and Practices](https://aka.ms/m365pnp)


