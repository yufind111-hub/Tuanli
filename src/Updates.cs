using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace Tuanli {
    // Downloads are user-initiated. Never take an executable path or command from release notes.
    internal static class Updates {
        const string Assets="https://github.com/yufind111-hub/Tuanli/releases/download/v";
        internal static bool Allowed(Uri uri){
            return uri.Scheme==Uri.UriSchemeHttps&&uri.IsDefaultPort&&uri.UserInfo.Length==0&&
                (uri.Host=="github.com"||uri.Host=="release-assets.githubusercontent.com"||uri.Host=="objects.githubusercontent.com");
        }
        static byte[] Fetch(Uri uri,int limit){
            for(int hops=0;hops<4&&Allowed(uri);hops++){
                var req=(HttpWebRequest)WebRequest.Create(uri);
                req.AllowAutoRedirect=false;req.UserAgent="Tuanli/4.1";req.Timeout=15000;req.ReadWriteTimeout=10000;
                using(var reply=(HttpWebResponse)req.GetResponse()){
                    if((int)reply.StatusCode>=300&&(int)reply.StatusCode<400){
                        uri=new Uri(uri,reply.Headers["Location"]);continue;
                    }
                    if(reply.StatusCode!=HttpStatusCode.OK||reply.ContentLength>limit)throw new InvalidDataException();
                    using(var stream=reply.GetResponseStream())
                    using(var result=new MemoryStream()){
                        var buffer=new byte[16384];int count;
                        while((count=stream.Read(buffer,0,buffer.Length))>0){
                            if(count+result.Length>limit)throw new InvalidDataException();
                            result.Write(buffer,0,count);
                        }
                        return result.ToArray();
                    }
                }
            }
            throw new InvalidDataException();
        }
        internal static bool Matches(byte[] bytes,string manifest){
            string hash;
            using(var sha=SHA256.Create())hash=BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");
            foreach(string line in manifest.Split('\n')){
                string[] a=line.Trim().Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);
                if(a.Length==2&&a[1]=="Tuanli-Setup.exe"&&String.Equals(a[0],hash,StringComparison.OrdinalIgnoreCase))return true;
            }
            return false;
        }
        internal static string Download(Version version){
            string root=Assets+version+"/";
            string manifest=Encoding.UTF8.GetString(Fetch(new Uri(root+"SHA256.txt"),8192));
            byte[] bytes=Fetch(new Uri(root+"Tuanli-Setup.exe"),16*1024*1024);
            if(!Matches(bytes,manifest))throw new InvalidDataException();
            string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Tuanli","Updates",Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            string path=Path.Combine(dir,"Tuanli-Setup.exe");
            using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))f.Write(bytes,0,bytes.Length);
            var name=AssemblyName.GetAssemblyName(path);
            if(name.Name!="Tuanli-Setup"||name.Version.Major!=version.Major||name.Version.Minor!=version.Minor||
                name.Version.Build!=version.Build||name.Version<=typeof(Pet).Assembly.GetName().Version||
                FileVersionInfo.GetVersionInfo(path).ProductName!="团栗")throw new InvalidDataException();
            return path;
        }
    }
}
