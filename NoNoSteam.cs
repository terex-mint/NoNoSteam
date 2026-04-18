using System;
using System.Collections.Generic;
using System.Reflection;
using Oxide.Core.Plugins;
using Newtonsoft.Json;
using Network;
using UnityEngine;
using Rust;

namespace Oxide.Plugins
{
    [Info("NoNoSteam", "Terex_mint", "1.1.0")]
    class NoNoSteam : RustPlugin
    {
        enum LogLevel { Low = 1, Medium = 2, High = 3 }

        private readonly Dictionary<ulong, uint> _appIdCache = new Dictionary<ulong, uint>();
        private Configuration _cfg;

        class Configuration
        {
            [JsonProperty("SkipUserIDCheck")]
            public bool SkipUserIDCheck { get; set; } = true;

            [JsonProperty("EnableLogging")]
            public bool EnableLogging { get; set; } = true;

            [JsonProperty("LogLevel")]
            public string LogLevel { get; set; } = "Low";

            [JsonProperty("ForceAllAsPirate")]
            public bool ForceAllAsPirate { get; set; } = false;

            public static Configuration Default() => new Configuration();
        }

        protected override void LoadConfig()
        {
            base.LoadConfig();
            try
            {
                _cfg = Config.ReadObject<Configuration>() ?? Configuration.Default();
            }
            catch (Exception ex)
            {
                PrintWarning($"[NoNoSteam] Config read error: {ex.Message}");
                _cfg = Configuration.Default();
            }
            SaveConfig();
            Log(LogLevel.Low, $"Config loaded — SkipUserIDCheck={_cfg.SkipUserIDCheck}, EnableLogging={_cfg.EnableLogging}, LogLevel={_cfg.LogLevel}, ForceAllAsPirate={_cfg.ForceAllAsPirate}");
        }

        protected override void LoadDefaultConfig()
        {
            _cfg = Configuration.Default();
            PrintWarning("[NoNoSteam] Default config created.");
        }

        protected override void SaveConfig() => Config.WriteObject(_cfg);

        private LogLevel ParseLevel()
        {
            if (Enum.TryParse(_cfg.LogLevel, true, out LogLevel parsed))
                return parsed;
            return LogLevel.Low;
        }

        private void Log(LogLevel level, string message)
        {
            if (!_cfg.EnableLogging) return;
            if ((int)level > (int)ParseLevel()) return;

            string prefix = level switch
            {
                LogLevel.Low    => "[NoNoSteam]",
                LogLevel.Medium => "[NoNoSteam][MED]",
                LogLevel.High   => "[NoNoSteam][DBG]",
                _               => "[NoNoSteam]"
            };

            PrintWarning($"{prefix} {message}");
        }

        private void LogConnection(Network.Connection conn, string stage)
        {
            if (!_cfg.EnableLogging || ParseLevel() < LogLevel.High) return;

            PrintWarning($"[NoNoSteam][DBG] ── {stage} ──────────────────────────");
            PrintWarning($"[NoNoSteam][DBG]   userid         : {conn.userid}");
            PrintWarning($"[NoNoSteam][DBG]   ownerid        : {conn.ownerid}");
            PrintWarning($"[NoNoSteam][DBG]   username       : {conn.username}");
            PrintWarning($"[NoNoSteam][DBG]   ipaddress      : {conn.ipaddress}");
            PrintWarning($"[NoNoSteam][DBG]   token length   : {conn.token?.Length ?? 0}");
            PrintWarning($"[NoNoSteam][DBG]   authStatusSteam: {conn.authStatusSteam}");
            PrintWarning($"[NoNoSteam][DBG]   authStatusEAC  : {conn.authStatusEAC}");
            PrintWarning($"[NoNoSteam][DBG]   os             : {conn.os}");

            if (conn.token != null && conn.token.Length >= 72)
            {
                try
                {
                    uint  appID = BitConverter.ToUInt32(conn.token, 72);
                    ulong sid1  = BitConverter.ToUInt64(conn.token, 12);
                    ulong sid2  = BitConverter.ToUInt64(conn.token, 64);
                    PrintWarning($"[NoNoSteam][DBG]   AppID (pos72)  : {appID}");
                    PrintWarning($"[NoNoSteam][DBG]   SteamID (p12)  : {sid1}");
                    PrintWarning($"[NoNoSteam][DBG]   SteamID (p64)  : {sid2}");
                }
                catch (Exception ex)
                {
                    PrintWarning($"[NoNoSteam][DBG]   Token parse error: {ex.Message}");
                }
            }
            else
            {
                PrintWarning(conn.token == null
                    ? "[NoNoSteam][DBG]   Token is NULL"
                    : $"[NoNoSteam][DBG]   Token too short: {conn.token.Length} bytes (need >=72)");
            }

            PrintWarning($"[NoNoSteam][DBG] ── END {stage} ──────────────────────");
        }

        void OnServerInitialized()
        {
            PrintWarning("════════════════════════════════════════");
            PrintWarning("  NoNoSteam v1.1.0 — loaded");
            PrintWarning($"  SkipUserIDCheck : {_cfg.SkipUserIDCheck}");
            PrintWarning($"  EnableLogging   : {_cfg.EnableLogging}");
            PrintWarning($"  LogLevel        : {_cfg.LogLevel}");
            PrintWarning($"  ForceAllAsPirate: {_cfg.ForceAllAsPirate}");
            PrintWarning("════════════════════════════════════════");
        }

        void Unload()           => PrintWarning("[NoNoSteam] Unloaded.");
        void OnServerShutdown() => PrintWarning("[NoNoSteam] Shutting down.");

        private object OnUserApprove(Network.Connection connection)
        {
            Log(LogLevel.High, "OnUserApprove triggered.");
            LogConnection(connection, "OnUserApprove / START");

            if (!_cfg.SkipUserIDCheck)
            {
                Log(LogLevel.Medium, "UserID check is ENABLED.");
                if (connection.userid == 0 || connection.ownerid == 0)
                {
                    PrintError($"[NoNoSteam] REJECTED — userid={connection.userid}, ownerid={connection.ownerid}");
                    ConnectionAuth.Reject(connection, "Invalid Steam ID");
                    return false;
                }
            }
            else
            {
                Log(LogLevel.High, "UserID check SKIPPED (SkipUserIDCheck=true).");
            }

            bool isPirate = CanPirate(connection, rebuild: true);
            Log(LogLevel.Medium, $"CanPirate = {isPirate}");

            if (!isPirate)
            {
                if (!_cfg.ForceAllAsPirate)
                {
                    Log(LogLevel.High, "Normal Steam auth — passing through.");
                    LogConnection(connection, "OnUserApprove / NOT_PIRATE");
                    return null;
                }

                Log(LogLevel.Medium, "ForceAllAsPirate=true — forcing licensed player through pirate path.");
            }

            Log(LogLevel.High, "Pirate path — reading SteamIDs from token.");

            ulong steamId1 = 0, steamId2 = 0;
            try
            {
                if (connection.token != null && connection.token.Length >= 72)
                {
                    steamId1 = BitConverter.ToUInt64(connection.token, 12);
                    steamId2 = BitConverter.ToUInt64(connection.token, 64);
                    Log(LogLevel.High, $"Token parsed — SteamID1={steamId1}, SteamID2={steamId2}");
                }
                else
                {
                    Log(LogLevel.Medium, $"Token too short or null ({connection.token?.Length ?? 0} bytes).");
                }
            }
            catch (Exception ex)
            {
                PrintError($"[NoNoSteam] Token read failed: {ex.Message}");
                ConnectionAuth.Reject(connection, "Invalid token");
                return false;
            }

            if (steamId1 == 0 && _cfg.ForceAllAsPirate && connection.userid != 0)
            {
                steamId1 = connection.userid;
                steamId2 = connection.userid;
                Log(LogLevel.Medium, $"ForceAllAsPirate: using connection.userid as SteamID — {steamId1}");
            }

            bool validSteamId = steamId1 != 0 && steamId1 == steamId2;
            Log(LogLevel.Medium, $"SteamID valid = {validSteamId}");

            if (!validSteamId)
            {
                if (_cfg.ForceAllAsPirate && connection.userid != 0)
                {
                    steamId1 = connection.userid;
                    Log(LogLevel.Medium, $"ForceAllAsPirate: SteamID mismatch tolerated, using connection.userid={steamId1}");
                }
                else
                {
                    PrintError($"[NoNoSteam] SteamID mismatch or zero — token1={steamId1}, token2={steamId2}. Rejected.");
                    ConnectionAuth.Reject(connection, "Invalid Steam ID");
                    return false;
                }
            }

            connection.userid        = steamId1;
            connection.ownerid       = steamId1;
            connection.authStatusEAC = "ok";
            connection.os            = "editor";
            Log(LogLevel.Medium, $"Identity set — SteamID={connection.userid}, os=editor, EAC=ok");

            try
            {
                Log(LogLevel.High, "Invoking EAC bypass methods.");
                MethodInfo authLocal  = typeof(EACServer).GetMethod("OnAuthenticatedLocal",  BindingFlags.Static | BindingFlags.NonPublic);
                MethodInfo authRemote = typeof(EACServer).GetMethod("OnAuthenticatedRemote", BindingFlags.Static | BindingFlags.NonPublic);

                if (authLocal  != null) { authLocal.Invoke(null,  new object[] { connection }); Log(LogLevel.High, "OnAuthenticatedLocal invoked."); }
                else                      Log(LogLevel.Medium, "OnAuthenticatedLocal not found — skipped.");

                if (authRemote != null) { authRemote.Invoke(null, new object[] { connection }); Log(LogLevel.High, "OnAuthenticatedRemote invoked."); }
                else                      Log(LogLevel.Medium, "OnAuthenticatedRemote not found — skipped.");
            }
            catch (Exception ex)
            {
                PrintError($"[NoNoSteam] EAC bypass failed: {ex.Message}");
                Log(LogLevel.High, $"EAC stack: {ex.StackTrace}");
            }

            try
            {
                Log(LogLevel.High, "Invoking connectionQueue.Join.");
                var joinMethod = SingletonComponent<ServerMgr>.Instance.connectionQueue
                    .GetType()
                    .GetMethod("Join", BindingFlags.Instance | BindingFlags.NonPublic);

                if (joinMethod != null)
                {
                    joinMethod.Invoke(SingletonComponent<ServerMgr>.Instance.connectionQueue, new object[] { connection });
                    Log(LogLevel.High, "Join invoked successfully.");
                }
                else
                {
                    PrintError("[NoNoSteam] Join method not found — rejecting.");
                    ConnectionAuth.Reject(connection, "Server error");
                    return false;
                }
            }
            catch (Exception ex)
            {
                PrintError($"[NoNoSteam] Join failed: {ex.Message}");
                Log(LogLevel.High, $"Join stack: {ex.StackTrace}");
                ConnectionAuth.Reject(connection, "Server error");
                return false;
            }

            string playerType = isPirate ? "Pirate" : "Licensed(forced)";
            Log(LogLevel.Low, $"[{playerType}] connected — {connection.userid} / {connection.username} / {connection.ipaddress}");
            LogConnection(connection, "OnUserApprove / SUCCESS");
            return false;
        }

        private void OnPlayerConnected(Network.Message packet)
        {
            Log(LogLevel.High, "OnPlayerConnected triggered.");

            if (packet.connection.os == "editor")
            {
                packet.connection.os      = "windows";
                packet.connection.ownerid = packet.connection.userid;
                Log(LogLevel.Medium, $"OS restored: editor -> windows for {packet.connection.userid}");
            }
        }

        public bool CanPirate(Connection connection, bool rebuild = false)
        {
            uint appId    = 0;
            int  tokenLen = connection.token?.Length ?? 0;

            Log(LogLevel.High, $"CanPirate — token length={tokenLen}, rebuild={rebuild}");

            if (tokenLen >= 200 && tokenLen <= 350)
            {
                if (rebuild || !_appIdCache.TryGetValue(connection.userid, out appId))
                {
                    try
                    {
                        appId = BitConverter.ToUInt32(connection.token, 72);
                        _appIdCache[connection.userid] = appId;
                        Log(LogLevel.High, $"AppID extracted from token: {appId}");
                    }
                    catch (Exception ex)
                    {
                        Log(LogLevel.Medium, $"AppID extraction failed: {ex.Message}");
                    }
                }
                else
                {
                    Log(LogLevel.High, $"AppID from cache: {appId}");
                }
            }
            else
            {
                Log(LogLevel.High, $"Token length {tokenLen} does not match pirate range [200-350].");
            }

            bool result = appId == 480;
            Log(LogLevel.High, $"CanPirate = {result} (AppID={appId}, expected=480)");
            return result;
        }
    }
}