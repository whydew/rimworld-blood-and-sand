using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Verse;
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
            SelfTest.Check(!id.NullOrEmpty() && id != "0", $"published: https://steamcommunity.com/sharedfiles/filedetails/?id={id}");
        }
    }
}
