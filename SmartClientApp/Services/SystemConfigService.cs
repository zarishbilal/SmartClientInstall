using System.Text;
using System.Xml;
using SmartClientApp.Models;

namespace SmartClientApp.Services
{
    /// <summary>
    /// SystemConfigService
    /// Generates the System.Config XML that SC Automate reads.
    /// Format is derived from the template file in PackageTemplates/SCAutomate/System.Config.
    ///
    /// Rules (confirmed from template):
    ///   - DeploymentId is always an empty self-closing element
    ///   - One Migration entry: 240722-InternalCredentials
    ///   - LastAccessed: local time with timezone offset, 7 fractional second digits
    ///   - Language: en-US, Credentials: false — always static
    /// </summary>
    public class SystemConfigService
    {
        public string GenerateXml(IList<PackageSite> sites)
        {
            if (sites is null || sites.Count == 0)
                throw new ArgumentException("At least one site is required.", nameof(sites));

            var now = DateTimeOffset.Now;

            var sb = new StringBuilder();
            var settings = new XmlWriterSettings
            {
                Indent = true,
                IndentChars = "  ",
                Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
                OmitXmlDeclaration = false
            };

            using (var writer = XmlWriter.Create(sb, settings))
            {
                writer.WriteStartDocument();

                writer.WriteStartElement("Configuration");
                writer.WriteAttributeString("xmlns", "xsi", null,
                    "http://www.w3.org/2001/XMLSchema-instance");
                writer.WriteAttributeString("xmlns", "xsd", null,
                    "http://www.w3.org/2001/XMLSchema");

                writer.WriteStartElement("Sites");

                foreach (var site in sites.OrderBy(s => s.SortOrder))
                {
                    writer.WriteStartElement("Site");
                    writer.WriteElementString("SiteId", site.SiteId.ToString());
                    writer.WriteElementString("DeploymentId", string.Empty);
                    writer.WriteElementString("SerialNumber", site.SerialNumber);
                    writer.WriteElementString("OrganizationName", site.OrganizationName);
                    writer.WriteElementString("EnvironmentInfo", site.EnvironmentInfo);
                    writer.WriteElementString("UserCredentials", string.Empty);
                    writer.WriteElementString("LastAccessed",
                        now.ToString("yyyy-MM-ddTHH:mm:ss.fffffffzzz"));
                    writer.WriteEndElement(); // </Site>
                }

                writer.WriteEndElement(); // </Sites>

                writer.WriteStartElement("Migrations");
                writer.WriteElementString("string", "240722-InternalCredentials");
                writer.WriteEndElement(); // </Migrations>

                writer.WriteElementString("Language", "en-US");
                writer.WriteElementString("Credentials", "false");

                writer.WriteEndElement(); // </Configuration>
                writer.WriteEndDocument();
            }

            return sb.ToString();
        }
    }
}
