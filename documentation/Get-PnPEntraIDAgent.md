---
Module Name: PnP.PowerShell
schema: 2.0.0
applicable: SharePoint Online
online version: https://pnp.github.io/powershell/cmdlets/Get-PnPEntraIDAgent.html
external help file: PnP.PowerShell.dll-Help.xml
title: Get-PnPEntraIDAgent
---

# Get-PnPEntraIDAgent

## SYNOPSIS

**Required Permissions**

  * Microsoft Graph API : One of Directory.Read.All, Directory.ReadWrite.All, User.Read.All, User.ReadWrite.All

Gets all agent users from Microsoft Entra ID.

## SYNTAX

```powershell
Get-PnPEntraIDAgent -Identity <EntraIDAgentPipeBind>
```

## DESCRIPTION
Retrieves all agent users from Microsoft Entra ID

## EXAMPLES

### EXAMPLE 1
```powershell
Get-PnPEntraIDAgent -Identity $agentID
```
Returns all agent users in the tenant.

## PARAMETERS

### -Connection
Optional connection to be used by the cmdlet. Retrieve the value for this parameter by either specifying -ReturnConnection on Connect-PnPOnline or by executing Get-PnPConnection.

```yaml
Type: PnPConnection
Parameter Sets: (All)

Required: False
Position: Named
Default value: None
Accept pipeline input: False
Accept wildcard characters: False
```

### -Identity
The Identity of the Entra ID Agent.

```yaml
Type: EntraIDAgentPipeBind
Parameter Sets: (All)

Required: False
Position: Named
Default value: None
Accept pipeline input: True (ByValue)
Accept wildcard characters: False
```

## RELATED LINKS

[Microsoft 365 Patterns and Practices](https://aka.ms/m365pnp)