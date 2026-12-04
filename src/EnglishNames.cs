using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;

namespace DeathWorkshop
{
    // Read only the two localization bundles used by this pinned Unity 2021 adapter.
    internal sealed class EnglishNames
    {
        readonly byte[] shared,english;
        const int MaxBundle=8*1024*1024;
        internal EnglishNames(string dataFolder)
        {
            string dir=Path.Combine(dataFolder,@"StreamingAssets\aa\StandaloneWindows64");
            shared=Unpack(Path.Combine(dir,"localization-assets-shared_assets_all.bundle"));
            english=Unpack(Path.Combine(dir,"localization-string-tables-english(en)_assets_all.bundle"));
        }
        internal Dictionary<string,string> Table(string table)
        {
            int s=AfterName(shared,table+" Shared Data");
            Data.Require(ReadText(shared,ref s)==table,"Localization table name mismatch.");
            ReadText(shared,ref s); // Collection GUID.
            var keys=Entries(shared,ref s);
            int e=AfterName(english,table+"_en");
            Data.Require(ReadText(english,ref e)=="en","Missing English locale.");
            e+=12; // Serialized shared-table PPtr.
            Data.Require(e>=0 && e<=english.Length,"Truncated localization table.");
            SkipMetadata(english,ref e);
            var values=Entries(english,ref e);
            var result=new Dictionary<string,string>(StringComparer.Ordinal);
            foreach(var pair in keys)if(values.TryGetValue(pair.Key,out var name)&&name.Length>0)result[pair.Value]=name;
            return result;
        }
        static int AfterName(byte[] data,string name)
        {
            byte[] n=Encoding.UTF8.GetBytes(name);
            for(int i=0;i<data.Length-n.Length-4;i+=4){
                if(BitConverter.ToInt32(data,i)==n.Length && data[i+4]==n[0] && n.SequenceEqual(data.Skip(i+4).Take(n.Length)))return Align(i+4+n.Length,4);
            }
            throw new InvalidDataException("Missing localization table: "+name);
        }
        static Dictionary<long,string> Entries(byte[] b,ref int pos)
        {
            int count=ReadInt(b,ref pos);Data.Require(count>=0 && count<=20000,"Invalid localization entry count.");
            var result=new Dictionary<long,string>();
            for(int i=0;i<count;i++){
                Data.Require(pos>=0 && pos<=b.Length-8,"Truncated localization entry.");
                long id=BitConverter.ToInt64(b,pos);pos+=8;
                Data.Require(!result.ContainsKey(id),"Duplicate localization entry ID.");
                result.Add(id,ReadText(b,ref pos));SkipMetadata(b,ref pos);
            }
            return result;
        }
        static void SkipMetadata(byte[] b,ref int pos)
        {
            int count=ReadInt(b,ref pos);Data.Require(count>=0 && count<=100 && count*8<=b.Length-pos,"Invalid localization metadata.");pos+=count*8;
        }
        static string ReadText(byte[] b,ref int pos)
        {
            int length=ReadInt(b,ref pos);Data.Require(length>=0 && length<=b.Length-pos,"Invalid localized text length.");
            string value=Data.Utf8.GetString(b,pos,length);pos=Align(pos+length,4);return value;
        }
        static int Align(int i,int n)=>(i+n-1)&~(n-1);
        static int ReadInt(byte[] b,ref int pos){Data.Require(pos>=0 && pos<=b.Length-4,"Truncated localization integer.");int v=BitConverter.ToInt32(b,pos);pos+=4;return v;}
        static int Big(byte[] b,ref int pos,int n)
        {
            Data.Require(n>=0 && pos>=0 && pos<=b.Length-n,"Truncated UnityFS header.");
            int value=0;
            try{for(int i=0;i<n;i++)value=checked(value*256+b[pos++]);}
            catch(OverflowException){throw new InvalidDataException("UnityFS header value overflow.");}
            return value;
        }
        static int EndString(byte[] b,int p){Data.Require(p>=0 && p<b.Length,"Incomplete UnityFS header.");int end=Array.IndexOf(b,(byte)0,p);Data.Require(end>=0,"Incomplete UnityFS header.");return end+1;}
        static byte[] Unpack(string path)
        {
            byte[] b=Data.LimitedRead(path,MaxBundle);
            Data.Require(b.Length>=16 && Encoding.ASCII.GetString(b,0,7)=="UnityFS","Unsupported localization archive.");
            int pos=8;Data.Require(Big(b,ref pos,4)==8,"Unsupported UnityFS version.");
            pos=EndString(b,EndString(b,pos))+8;
            Data.Require(pos>=0 && pos<=b.Length-12,"Incomplete UnityFS header.");
            int compressed=Big(b,ref pos,4),size=Big(b,ref pos,4),flags=Big(b,ref pos,4);
            pos=Align(pos,16);Data.Require(pos>=0 && pos<=b.Length && (flags&0x80)==0,"Unexpected UnityFS directory placement.");
            byte[] blocks=Decode(b,pos,compressed,size,flags&63);pos+=compressed;if((flags&512)!=0)pos=Align(pos,16);
            Data.Require(blocks.Length>=20,"Incomplete UnityFS block table.");
            int cur=16,count=Big(blocks,ref cur,4);
            Data.Require(count>=0 && count<=1024 && count*10<=blocks.Length-cur,"Invalid UnityFS block count.");
            using(var stream=new MemoryStream()){
                for(int i=0;i<count;i++){
                    int plain=Big(blocks,ref cur,4),z=Big(blocks,ref cur,4),codec=Big(blocks,ref cur,2)&63;
                    Data.Require(plain<=MaxBundle-stream.Length,"Localization archive exceeds size limit.");
                    var block=Decode(b,pos,z,plain,codec);pos+=z;stream.Write(block,0,block.Length);
                }
                return stream.ToArray();
            }
        }
        static int Length(byte[] bytes,ref int cursor,int end,int nibble)
        {
            if(nibble<15)return nibble;
            int length=15,part;
            do{Data.Require(cursor<end,"Incomplete LZ4 length.");part=bytes[cursor++];length=checked(length+part);}while(part==255);
            return length;
        }
        static byte[] Decode(byte[] source,int pos,int compressed,int length,int codec)
        {
            Data.Require(pos>=0 && compressed>=0 && compressed<=source.Length-pos && length>=0 && length<=MaxBundle,"Invalid UnityFS block size.");
            var output=new byte[length];
            if(codec==0){Data.Require(length==compressed,"Invalid raw block.");Buffer.BlockCopy(source,pos,output,0,length);return output;}
            Data.Require(codec==2 || codec==3,"Unsupported UnityFS compression.");
            int end=pos+compressed,write=0;
            while(pos<end){
                int token=source[pos++],lit=Length(source,ref pos,end,token>>4);
                Data.Require(lit<=end-pos && lit<=length-write,"Invalid LZ4 literals.");
                Buffer.BlockCopy(source,pos,output,write,lit);pos+=lit;write+=lit;if(pos==end)break;
                Data.Require(end-pos>=2,"Incomplete LZ4 match.");
                int offset=source[pos]|(source[pos+1]<<8);pos+=2;
                int copy=checked(4+Length(source,ref pos,end,token&15));
                Data.Require(offset>0 && offset<=write && copy<=length-write,"Invalid LZ4 match.");
                for(int i=0;i<copy;i++){output[write]=output[write-offset];write++;}
            }
            Data.Require(write==length,"Incomplete UnityFS output.");return output;
        }
    }
}
