---
Module Name: PnP.PowerShell
title: New-PnPEntraIDAgent
schema: 2.0.0
applicable: SharePoint Online
external help file: PnP.PowerShell.dll-Help.xml
online version: https://pnp.github.io/powershell/cmdlets/New-PnPEntraIDAgent.html
---

# New-PnPEntraIDAgent

## SYNOPSIS

**Required Permissions**

  * Microsoft Graph API : AgentIdUser.ReadWrite.IdentityParentedBy

Creates a new agent user in Microsoft Entra ID.

## SYNTAX

```powershell
New-PnPEntraIDAgent -DisplayName <String> -MailNickname <String> -UserPrincipalName <String> -IdentityParentId <Guid> [-AccountEnabled <bool>]
```

## DESCRIPTION
Creates a new Agent user.

## EXAMPLES

### EXAMPLE 1

```powershell
New-PnPEntraIDAgent -DisplayName 'Career Plan' -MailNickname 'CareerPlan' -UserPrincipalName 'CareerPlan@contoso.onmicrosoft.com' -IdentityParentId '7734edaa-5cd9-4745-b008-bedda2b37dc1'
```

Creates a new agent user with the provided properties.

## PARAMETERS

### -AccountEnabled
Set to ``true` by default to enable the account immediately.

```yaml
Type: bool
Parameter Sets: (All)

Required: false
Position: Named
Default value: true
Accept pipeline input: False
Accept wildcard characters: False
```

### -DisplayName
Display name shown in the directory.

```yaml
Type: String
Parameter Sets: (All)

Required: True
Position: Named
Default value: None
Accept pipeline input: False
Accept wildcard characters: False
```

### -MailNickname
Alias used when provisioning a mailbox. Must be unique in the tenant.

```yaml
Type: String
Parameter Sets: (All)

Required: True
Position: Named
Default value: None
Accept pipeline input: False
Accept wildcard characters: False
```

### -UserPrincipalName
Sign-in name in user@domain format. Must use a verified domain in the tenant.

```yaml
Type: String
Parameter Sets: (All)

Required: True
Position: Named
Default value: None
Accept pipeline input: False
Accept wildcard characters: False
```

### -IdentityParentId
Object ID of the agent identity that owns this user account. This value is immutable after creation.

```yaml
Type: GUID
Parameter Sets: (All)

Required: True
Position: Named
Default value: None
Accept pipeline input: False
Accept wildcard characters: False
```

## RELATED LINKS

[Microsoft 365 Patterns and Practices](https://aka.ms/m365pnp)
[Create and delete an agent's user account](https://learn.microsoft.com/en-us/entra/agent-id/create-delete-agent-user-account)
