using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Verse;
using Steamworks;
using Verse.Steam;

namespace BloodAndSand
{
    public static partial class SelfTestScripts
    {
        /// <summary>
        /// Not a test: publishes the deployed mod to the Steam Workshop through RimWorld's own uploader,
        /// the code the mod manager's Upload button runs. Needs the Steam client running and logged in.
        /// </summary>
        private static IEnumerable<Func<bool>> WorkshopUpload()
        {
            ModMetaData mod = ModLister.GetActiveModWithIdentifier("matt.bloodandsand", ignorePostfix: true);
            if (!SelfTest.Check(mod != null, "the mod is active") || !SelfTest.Check(SteamManager.Initialized, "Steam is running")) yield break;
            MethodInfo upload = typeof(Workshop).GetMethod("BakeAndUpload", BindingFlags.Static | BindingFlags.NonPublic);
            if (!SelfTest.Check(upload != null, "found the Workshop uploader")) yield break;
            SelfTest.Info($"uploading {mod.Name} from {mod.RootDir.FullName}");
            upload.Invoke(null, new object[] { mod });
            yield return Frames(30);
            yield return () => Workshop.CurStage == WorkshopInteractStage.None && !LongEventHandler.AnyEventNowOrWaiting;
            string idFile = Path.Combine(mod.RootDir.FullName, "About", "PublishedFileId.txt");
            string id = File.Exists(idFile) ? File.ReadAllText(idFile).Trim() : null;
            if (!SelfTest.Check(!id.NullOrEmpty() && id != "0", $"uploaded: https://steamcommunity.com/sharedfiles/filedetails/?id={id}")) yield break;

            // RimWorld's uploader never sets visibility, and a new item starts private: make it public.
            UGCUpdateHandle_t handle = SteamUGC.StartItemUpdate(SteamUtils.GetAppID(), new PublishedFileId_t(ulong.Parse(id)));
            SteamUGC.SetItemVisibility(handle, ERemoteStoragePublishedFileVisibility.k_ERemoteStoragePublishedFileVisibilityPublic);
            SubmitItemUpdateResult_t? result = null;
            var call = CallResult<SubmitItemUpdateResult_t>.Create((r, ioFailure) => result = r);
            call.Set(SteamUGC.SubmitItemUpdate(handle, null));
            yield return () => result != null;
            SelfTest.Check(result.Value.m_eResult == EResult.k_EResultOK, $"visibility set to public ({result.Value.m_eResult})");
            SelfTest.Info($"needs to accept the Workshop legal agreement: {result.Value.m_bUserNeedsToAcceptWorkshopLegalAgreement}");
        }

        /// <summary>
        /// Not a test: adds every image in the BS_SHOTS_DIR folder to the published Workshop item as an extra
        /// screenshot. Run it once per new set; it adds and never replaces.
        /// </summary>
        private static IEnumerable<Func<bool>> WorkshopShots()
        {
            ModMetaData mod = ModLister.GetActiveModWithIdentifier("matt.bloodandsand", ignorePostfix: true);
            string dir = Environment.GetEnvironmentVariable("BS_SHOTS_DIR");
            if (!SelfTest.Check(mod != null && SteamManager.Initialized, "the mod is active and Steam is running")
                || !SelfTest.Check(dir != null && Directory.Exists(dir), $"screenshot folder {dir} exists")) yield break;
            string id = File.ReadAllText(Path.Combine(mod.RootDir.FullName, "About", "PublishedFileId.txt")).Trim();
            UGCUpdateHandle_t handle = SteamUGC.StartItemUpdate(SteamUtils.GetAppID(), new PublishedFileId_t(ulong.Parse(id)));
            string[] shots = Directory.GetFiles(dir, "*.jpg");
            Array.Sort(shots, StringComparer.Ordinal);
            foreach (string shot in shots)
                SelfTest.Check(SteamUGC.AddItemPreviewFile(handle, Path.GetFullPath(shot), EItemPreviewType.k_EItemPreviewType_Image), $"queued {Path.GetFileName(shot)}");
            SubmitItemUpdateResult_t? result = null;
            var call = CallResult<SubmitItemUpdateResult_t>.Create((r, ioFailure) => result = r);
            call.Set(SteamUGC.SubmitItemUpdate(handle, "Screenshots"));
            yield return () => result != null;
            SelfTest.Check(result.Value.m_eResult == EResult.k_EResultOK, $"{shots.Length} screenshots uploaded ({result.Value.m_eResult})");
        }
    }
}
