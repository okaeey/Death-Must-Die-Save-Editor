using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using System.Runtime.InteropServices;

namespace DeathWorkshop
{
    internal static class Discovery
    {
        [DllImport("shell32.dll")] static extern int SHGetKnownFolderPath(ref Guid id,uint flags,IntPtr token,out IntPtr path);
        internal static string Saves {
            get {
                var id=new Guid("A520A1A4-1780-4FF6-BD18-167343C5AF16");
                IntPtr p;string low;
                if(SHGetKnownFolderPath(ref id,0,IntPtr.Zero,out p)==0){
                    try {low=Marshal.PtrToStringUni(p);}finally{Marshal.FreeCoTaskMem(p);}
                }else low=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),@"AppData\LocalLow");
                string suffix=@"Realm Archive\Death Must Die\Saves";
                var known=Path.Combine(low,suffix);
                var fallback=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),@"AppData\LocalLow",suffix);
                return Directory.Exists(known)||!Directory.Exists(fallback)?known:fallback;
            }
        }
        static IEnumerable<string> SteamRoots()
        {
            foreach(var key in new[]{@"HKEY_CURRENT_USER\Software\Valve\Steam",@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam",@"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam"}){
                string value=null;
                try{value=(Registry.GetValue(key,"SteamPath",null)??Registry.GetValue(key,"InstallPath",null)) as string;}catch(System.Security.SecurityException){}
                if(!string.IsNullOrWhiteSpace(value))yield return value;
            }
            yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam");
        }
        static IEnumerable<KeyValuePair<string,string>> Pairs(string file)
        {
            if(!File.Exists(file))yield break;
            string data;
            try{data=System.Text.Encoding.UTF8.GetString(Data.LimitedRead(file,4*1024*1024));}
            catch(IOException){yield break;}catch(UnauthorizedAccessException){yield break;}
            foreach(Match m in Regex.Matches(data,@"""([^""\\]+)""\s+""((?:\\.|[^""\\])*)"""))
                yield return new KeyValuePair<string,string>(m.Groups[1].Value,m.Groups[2].Value.Replace(@"\\",@"\").Replace("\\\"","\""));
        }
        internal static IEnumerable<string> Games(IEnumerable<string> roots=null)
        {
            var found=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var root in (roots??SteamRoots()).Distinct(StringComparer.OrdinalIgnoreCase)){
                var libraries=Pairs(Path.Combine(root,@"steamapps\libraryfolders.vdf"))
                    .Where(x=>x.Key=="path"||x.Key.All(char.IsDigit)).Select(x=>x.Value).Where(Path.IsPathRooted);
                foreach(var library in new[]{root}.Concat(libraries)){
                    var apps=Path.Combine(library,"steamapps");
                    string name=Pairs(Path.Combine(apps,"appmanifest_2334730.acf")).FirstOrDefault(x=>x.Key=="installdir").Value??"Death Must Die";
                    if(name=="."||name==".."||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0)continue;
                    var path=Path.GetFullPath(Path.Combine(apps,"common",name));
                    if(File.Exists(Path.Combine(path,"Death Must Die.exe")) && Directory.Exists(Path.Combine(path,"Death Must Die_Data")) && found.Add(path))yield return path;
                }
            }
        }
        internal static string Game=>Games().FirstOrDefault()??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),@"Steam\steamapps\common\Death Must Die");
    }
}
