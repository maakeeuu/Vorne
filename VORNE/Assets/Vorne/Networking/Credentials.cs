using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Vorne.Domain;

namespace Vorne.Networking
{
    internal sealed class HostIdentity
    {
        public readonly byte[] Certificate;
        public readonly string Secret;
        public string Thumbprint=>Digest.Of(Certificate);
        static readonly string[] NewLines={"\r\n","\n"};
        public static string Pem(string type,byte[] data)=>
            "-----BEGIN "+type+"-----\n"+Convert.ToBase64String(data,Base64FormattingOptions.InsertLineBreaks)+"\n-----END "+type+"-----\n";
        public HostIdentity(string directory,string helper)
        {
            string path=Path.Combine(directory,"authority.key");
            if(!File.Exists(path))
            {
                if(File.Exists(Path.Combine(directory,"islands.sav"))||File.Exists(Path.Combine(directory,"islands.sav.bak")))
                    throw new InvalidDataException("Сначала восстановите ключ хоста из копии мира.");
                if(!File.Exists(helper))throw new FileNotFoundException("Отсутствует VorneIdentity.exe.");
                var info=new ProcessStartInfo(helper){CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true};
                using var process=Process.Start(info);
                var output=process.StandardOutput.ReadToEndAsync();
                if(!process.WaitForExit(20000)||process.ExitCode!=0) throw new InvalidOperationException("Не удалось создать сертификат хоста Windows.");
                string text=output.GetAwaiter().GetResult();
                if(text.Length<500||text.Length>8192)throw new InvalidDataException("Размер ключа.");
                File.WriteAllText(path+".new",text,new UTF8Encoding(false));
                File.Move(path+".new",path);
            }
            if(new FileInfo(path).Length>8192) throw new InvalidDataException("Некорректный ключ хоста.");
            string[] lines=File.ReadAllText(path).Split(NewLines,StringSplitOptions.RemoveEmptyEntries);
            if(lines.Length!=2)throw new InvalidDataException("Некорректный ключ хоста.");
            Certificate=Convert.FromBase64String(lines[0]);
            using var certificate=new X509Certificate2(Certificate);
            if(certificate.NotAfter.ToUniversalTime()<=DateTime.UtcNow) throw new InvalidOperationException("Истёк срок сертификата мира.");
            Secret=Pem("PRIVATE KEY",Convert.FromBase64String(lines[1]));
        }
    }

    public static class Credentials
    {
        public static byte[] RandomBytes(int count)
        {
            byte[] data=new byte[count];
            using var rng=RandomNumberGenerator.Create();rng.GetBytes(data);return data;
        }
        public static byte[] Profile(string directory,string fingerprint)
        {
            if(fingerprint==null || fingerprint.Length!=64) throw new ArgumentException("Fingerprint");
            foreach(char c in fingerprint) if(!Uri.IsHexDigit(c))throw new ArgumentException("Fingerprint");
            Directory.CreateDirectory(directory);
            string path=Path.Combine(directory,fingerprint+".token");
            if(!File.Exists(path))
            {
                using var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);
                byte[] key=RandomBytes(32);f.Write(key,0,key.Length);f.Flush(true);
                return key;
            }
            if(new FileInfo(path).Length!=32)throw new InvalidDataException("Повреждён профиль игрока.");
            return File.ReadAllBytes(path);
        }
        static byte[] Derive(string password,byte[] salt)
        {
            using var pbkdf=new Rfc2898DeriveBytes(password,salt,160000,HashAlgorithmName.SHA256);
            return pbkdf.GetBytes(32);
        }
        public static string Verifier(string value)
        {
            if(string.IsNullOrEmpty(value))return "";
            if(Encoding.UTF8.GetByteCount(value)>96)throw new ArgumentException("Пароль слишком длинный.");
            byte[] salt=RandomBytes(16);
            return "pbkdf2-v1."+Convert.ToBase64String(salt)+"."+Convert.ToBase64String(Derive(value,salt));
        }
        public static bool Verify(string password,string verifier)
        {
            if(string.IsNullOrEmpty(verifier))return true;
            if(verifier.Length>128||string.IsNullOrEmpty(password)||Encoding.UTF8.GetByteCount(password)>96)return false;
            string[] fields=verifier.Split('.');
            if(fields.Length!=3||fields[0]!="pbkdf2-v1")return false;
            try
            {
                byte[] salt=Convert.FromBase64String(fields[1]), expected=Convert.FromBase64String(fields[2]);
                if(expected.Length!=32||salt.Length!=16)return false;
                return CryptographicOperations.FixedTimeEquals(Derive(password,salt),expected);
            }
            catch(FormatException){return false;}
        }
    }
}
