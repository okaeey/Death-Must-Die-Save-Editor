using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace DeathWorkshop
{
    internal sealed class Installation
    {
        internal const string Product = "0.8.8a", Build = "21650210";
        internal static string DefaultGame=>Discovery.Game;
        internal static string DefaultSaves=>Discovery.Saves;
        internal static readonly Dictionary<string,string> Fingerprints=new Dictionary<string,string> {
            {@"StreamingAssets\aa\StandaloneWindows64\localization-assets-shared_assets_all.bundle","BFECFF026120BC0BC8A6A198BBAD17DDCD4E682CA6A5043134C129AA02AC9D5C"},
            {@"StreamingAssets\aa\StandaloneWindows64\localization-string-tables-english(en)_assets_all.bundle","19578515FC015FD79178D0CA2AB387BBF91CCFFED571094C8F77A48C7A5B929F"},
            {"sharedassets0.assets","614DDE4DB0124B14F60D443DCDBC914B72F851B4859761760ED6003C16437D4D"},
            {"globalgamemanagers","98DD143DEB1DC3226D9C36D89E091D3B3702778733681E53F5C0075893034C7A"},
            {@"Managed\Death.dll","A73EF6F91F97E1F2EF5152C019EA1D20E16A36BB42D17B86F905829B70A9B39C"},
            {@"Managed\Claw.App.dll","626EF23C381FA1B4EBBD95319B543CFCD1D25D9D5E95775C8BEFF16E578A5816"},
            {@"Managed\Death.Utils.dll","D51EBC0F60343BDE7A64606EDA2780243344FF34C9148BFE3467358E5785D399"},
            {@"Managed\Claw.Core.dll","BC2C36EAF0D87A5AD555C005AF8CFFD3EE32F6395743D4589CFA55AA9ED6A778"},
            {@"Managed\Death.Achievements.dll","E699C35807FB0A78D7188360897B793617AC662F765EE21E8C14F3F928DCEB3D"},
            {@"Managed\Death.Platforms.dll","5EE536D9FA42D43628102F22135F12D9B44FCD65DB709365B858323F093D9F73"}
        };
        internal readonly string Game;
        internal string Folder=>Path.Combine(Game,"Death Must Die_Data");
        internal Installation(string game) { Game=Path.GetFullPath(game); Verify(); }
        internal void Verify()
        {
            Data.Require(File.Exists(Path.Combine(Game,"Death Must Die.exe")),"Choose the folder containing Death Must Die.exe.");
            var steam=Path.GetFullPath(Path.Combine(Game,@"..\..\appmanifest_2334730.acf"));
            if(File.Exists(steam)) Data.Require(Regex.Match(File.ReadAllText(steam),@"""buildid""\s+""(\d+)""").Groups[1].Value==Build,
                "The Steam build has changed. Save editing requires a compatibility update.");
            foreach(var pair in Fingerprints)
                Data.Require(File.Exists(Path.Combine(Folder,pair.Key)) && Data.FileHash(Path.Combine(Folder,pair.Key))==pair.Value,"Unsupported game data: "+pair.Key+". Editing is locked until compatibility is checked.");
        }
    }
}
