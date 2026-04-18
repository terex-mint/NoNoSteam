# NoNoSteam

**Version:** 1.1.0  
**Author:** Terex_mint  
**License:** [Proprietary](./LICENSE (EN)) - all rights reserved

---

## Description

NoNoSteam is an Oxide-based plugin for Rust servers that allows players with non-Steam clients to connect to the server. The plugin intercepts the standard Steam authentication, extracts the SteamID directly from the connection token, and bypasses EAC verification through internal engine methods.

Supported platforms: **Windows** and **Linux** - the server operating system does not matter.

---

## Features

- **Steam authentication bypass** - intercepts `OnUserApprove` and handles connections with App ID 480 (Spacewar - the marker used by non-Steam launchers)
- **EAC bypass** - uses reflection to invoke `OnAuthenticatedLocal` / `OnAuthenticatedRemote`, marking the connection as trusted
- **Flexible logging** - three levels of detail: from brief connection records to a full debug dump of the token

---

## How a non-Steam client is detected

```
Incoming token  →  length 200–350 bytes  →  read AppID at position 72
  AppID == 480  →  non-Steam client      →  non-Steam authorization path
  AppID != 480  →  licensed client       →  standard pass-through (or ForceAllAsPirate)
```

App ID `480` is Spacewar - the standard Steamworks placeholder used by most non-Steam launchers for Rust.

---

## Installation

1. **Stop the server**  
   Before making any changes, the server must be properly shut down - via console or control panel.

2. **Add required launch parameters** ⚠️  
   Without these parameters the plugin will not work correctly. Open the server startup script and add:
   ```
   +server.secure 1 +server.encryption 1 +server.authtimeout 840000
   ```

   | Parameter | Value | Description |
   |---|---|---|
   | `+server.secure` | `1` | Reduces the server secure mode level (default `2`) - required for correct processing of non-Steam client authorization tokens |
   | `+server.encryption` | `1` | Reduces the connection encryption level (default `2`) - required for the correct token structure from which the plugin extracts the SteamID |
   | `+server.authtimeout` | `840000` | Sets the authentication timeout in milliseconds (~14 minutes) - prevents premature disconnection during non-Steam client authorization |

   Example launch line:
   ```
   RustDedicated -batchmode +server.secure 1 +server.encryption 1 +server.authtimeout 840000 ...
   ```

3. **Place the plugin file in the plugins folder**  
   The file `NoNoSteam.cs` must be placed in the `oxide/plugins/` directory.

4. **Start the server**  
   Oxide will automatically compile and load the plugin on startup.  
   A banner will appear in the console - this confirms the plugin has loaded correctly:
   ```
   ════════════════════════════════════════
     NoNoSteam v1.1.0 - loaded
     SkipUserIDCheck : True
     EnableLogging   : True
     LogLevel        : Low
     ForceAllAsPirate: False
   ════════════════════════════════════════
   ```

5. **Configure the plugin** *(optional)*  
   After the first launch, the file `oxide/config/NoNoSteam.json` will be created. If needed, adjust the parameters (see section below) and apply them with the following console command:
   ```
   oxide.reload NoNoSteam
   ```

---

## Configuration

File: `oxide/config/NoNoSteam.json`

```json
{
  "SkipUserIDCheck": true,
  "EnableLogging": true,
  "LogLevel": "Low",
  "ForceAllAsPirate": false
}
```

| Parameter | Type | Default | Description |
|---|---|---|---|
| `SkipUserIDCheck` | bool | `true` | Skip the `userid`/`ownerid` non-zero check. If `false` - players with `userid=0` will be rejected with `Invalid Steam ID` |
| `EnableLogging` | bool | `true` | Enable event logging to the server console. If `false` - the plugin runs silently |
| `LogLevel` | string | `"Low"` | Log detail level: `Low`, `Medium`, `High` |
| `ForceAllAsPirate` | bool | `false` | Routes all players, including licensed ones, through the non-Steam authorization path. For testing only - recommended value in production is `false` |

---

## Log levels

| Level | What is logged |
|---|---|
| `Low` | Facts only: who connected, player type (non-Steam / licensed), SteamID, IP. Recommended for production |
| `Medium` | Adds intermediate steps: `CanPirate` result, `ForceAllAsPirate` decisions, applied values, short token warnings |
| `High` | Full debug: dump of all `Connection` fields, AppID and SteamID from token, every reflection step. Use only for debugging |

---

## Console commands

| Command | Description |
|---|---|
| `oxide.reload NoNoSteam` | Reload the plugin (applies config changes) |
| `oxide.unload NoNoSteam` | Unload the plugin |
| `oxide.load NoNoSteam` | Load the plugin |

---

## Community

Still have questions? Join the plugin community:

- [discord.gg/y69bBJREUm](https://discord.gg/y69bBJREUm)

---

## Support the project

If you found the plugin useful, you can support the author with a donation:

- [donationalerts.com/r/terex_mint](https://www.donationalerts.com/r/terex_mint)
- [dalink.to/terex_mint](https://dalink.to/terex_mint)

---

## License

Copyright © 2026 Terex_mint. All rights reserved.  
Use, copying and distribution without written permission from the author is prohibited.  
See [LICENSE](./LICENSE (EN)) for details.
