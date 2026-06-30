using System;
using System.Security.Cryptography.X509Certificates;
using System.Security.Cryptography.Xml;
using System.Xml;
using OktaSamlIntegration.Core.Configuration;

namespace OktaSamlIntegration.Infrastructure.Cryptography
{
    public class XmlSignatureVerifier
    {
        public static bool VerifySignature(XmlDocument doc, string base64Certificate)
        {
            if (doc == null) throw new ArgumentNullException(nameof(doc));
            if (string.IsNullOrEmpty(base64Certificate)) throw new ArgumentException("Signing certificate cannot be null or empty.", nameof(base64Certificate));

            // Load signing certificate
            byte[] certBytes = Convert.FromBase64String(base64Certificate);
            using (var cert = X509CertificateLoader.LoadCertificate(certBytes))
            {
                // Find ds:Signature element
                var nsManager = new XmlNamespaceManager(doc.NameTable);
                nsManager.AddNamespace("ds", "http://www.w3.org/2000/09/xmldsig#");
                
                var signatureNode = doc.SelectSingleNode("//ds:Signature", nsManager);
                if (signatureNode == null)
                {
                    throw new InvalidOperationException("No XML Digital Signature found in the document.");
                }

                var signedXml = new SignedXml(doc);
                signedXml.LoadXml((XmlElement)signatureNode);

                // Perform cryptographic validation using the IdP public key
                return signedXml.CheckSignature(cert, true);
            }
        }
    }
}
