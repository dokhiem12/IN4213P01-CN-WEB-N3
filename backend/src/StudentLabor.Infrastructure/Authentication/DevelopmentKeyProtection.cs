using System.Runtime.Versioning;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;
using Microsoft.Extensions.Logging.Abstractions;

namespace StudentLabor.Infrastructure.Authentication;

public static class DevelopmentKeyProtection
{
    [SupportedOSPlatform("windows")]
    public static int EncryptExistingKeys(string directory)
    {
        if (!Directory.Exists(directory)) return 0;
        var encryptor = new DpapiXmlEncryptor(false, NullLoggerFactory.Instance);
        var decryptor = new DpapiXmlDecryptor((IServiceProvider?)null);
        var count = 0;
        foreach (var file in Directory.EnumerateFiles(directory, "key-*.xml"))
        {
            var document = XDocument.Load(file, LoadOptions.PreserveWhitespace);
            var secrets = document.Descendants().Where(element =>
                element.Name.LocalName == "masterKey" &&
                element.Attributes().Any(attribute => attribute.Name.LocalName == "requiresEncryption" &&
                    attribute.Value == "true")).ToArray();
            if (secrets.Length == 0) continue;
            foreach (var secret in secrets)
            {
                var encrypted = encryptor.Encrypt(secret);
                var decrypted = decryptor.Decrypt(encrypted.EncryptedElement);
                if (!XNode.DeepEquals(XElement.Parse(decrypted.ToString()), XElement.Parse(secret.ToString())))
                    throw new InvalidOperationException("DPAPI verification failed before saving the key.");
                secret.ReplaceWith(new XElement(XName.Get("encryptedSecret", "http://schemas.asp.net/2015/03/dataProtection"),
                    new XAttribute("decryptorType", encrypted.DecryptorType.AssemblyQualifiedName!),
                    encrypted.EncryptedElement));
            }

            // Replace only after the complete encrypted document has been flushed and validated.
            var temporary = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                document.Save(stream);
                stream.Flush(true);
            }
            File.Replace(temporary, file, null);
            count++;
        }
        return count;
    }
}
