using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using System.Xml;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OktaSamlIntegration.Core.Configuration;
using OktaSamlIntegration.Core.Interfaces;
using OktaSamlIntegration.Core.Models;
using OktaSamlIntegration.Infrastructure.Cryptography;

namespace OktaSamlIntegration.Infrastructure.Services
{
    public class SamlValidator : ISamlValidator
    {
        private readonly SamlSettings _settings;
        private readonly IReplayDetector _replayDetector;
        private readonly ILogger<SamlValidator> _logger;

        public SamlValidator(
            IOptions<SamlSettings> settings,
            IReplayDetector replayDetector,
            ILogger<SamlValidator> logger)
        {
            _settings = settings?.Value ?? throw new ArgumentNullException(nameof(settings));
            _replayDetector = replayDetector ?? throw new ArgumentNullException(nameof(replayDetector));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public async Task<SamlValidationResult> ValidateResponseAsync(string base64Response, string expectedInResponseTo)
        {
            if (string.IsNullOrEmpty(base64Response))
            {
                return SamlValidationResult.Failure("SAML response is empty.", "EMPTY_RESPONSE");
            }

            try
            {
                // 1. Decode SAMLResponse
                byte[] responseBytes = Convert.FromBase64String(base64Response);
                string xmlString = Encoding.UTF8.GetString(responseBytes);
                
                var xmlDoc = new XmlDocument { XmlResolver = null }; // Secure from XML external entity injection
                xmlDoc.LoadXml(xmlString);

                // Initialize Namespaces
                var nsManager = new XmlNamespaceManager(xmlDoc.NameTable);
                nsManager.AddNamespace("samlp", "urn:oasis:names:tc:SAML:2.0:protocol");
                nsManager.AddNamespace("saml", "urn:oasis:names:tc:SAML:2.0:assertion");
                nsManager.AddNamespace("ds", "http://www.w3.org/2000/09/xmldsig#");

                // 2. Cryptographic Digital Signature Verification
                bool isSignatureValid = false;
                try
                {
                    isSignatureValid = XmlSignatureVerifier.VerifySignature(xmlDoc, _settings.SigningCertificate);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "XML signature verification threw an exception.");
                    return SamlValidationResult.Failure("XML digital signature validation failed.", "INVALID_SIGNATURE_EXCEPTION", ex);
                }

                if (!isSignatureValid)
                {
                    return SamlValidationResult.Failure("SAML digital signature is invalid.", "INVALID_SIGNATURE");
                }

                // 3. Extract Response status
                var statusNode = xmlDoc.SelectSingleNode("/samlp:Response/samlp:Status/samlp:StatusCode/@Value", nsManager);
                if (statusNode == null || statusNode.Value != "urn:oasis:names:tc:SAML:2.0:status:Success")
                {
                    string statusValue = statusNode?.Value ?? "Unknown";
                    return SamlValidationResult.Failure($"Identity Provider returned non-success status: {statusValue}", "IDP_STATUS_ERROR");
                }

                // 4. Validate InResponseTo (Correlation identifier)
                var inResponseToNode = xmlDoc.SelectSingleNode("/samlp:Response/@InResponseTo", nsManager);
                if (inResponseToNode == null || inResponseToNode.Value != expectedInResponseTo)
                {
                    string receivedVal = inResponseToNode?.Value ?? "null";
                    return SamlValidationResult.Failure($"InResponseTo mismatch. Expected '{expectedInResponseTo}' but received '{receivedVal}'. Possible CSRF or unsolicited login.", "INRESPONSETO_MISMATCH");
                }

                // 5. Extract Assertion Node
                var assertionNode = xmlDoc.SelectSingleNode("//saml:Assertion", nsManager);
                if (assertionNode == null)
                {
                    return SamlValidationResult.Failure("SAML Response does not contain an Assertion.", "MISSING_ASSERTION");
                }

                // 6. Validate Issuer
                var issuerNode = assertionNode.SelectSingleNode("saml:Issuer", nsManager);
                if (issuerNode == null || issuerNode.InnerText.Trim() != _settings.Issuer)
                {
                    string receivedIssuer = issuerNode?.InnerText ?? "null";
                    return SamlValidationResult.Failure($"Issuer mismatch. Expected '{_settings.Issuer}' but received '{receivedIssuer}'.", "ISSUER_MISMATCH");
                }

                // 7. Validate Audience
                var audienceNode = assertionNode.SelectSingleNode("saml:Conditions/saml:AudienceRestriction/saml:Audience", nsManager);
                if (audienceNode == null || audienceNode.InnerText.Trim() != _settings.Audience)
                {
                    string receivedAudience = audienceNode?.InnerText ?? "null";
                    return SamlValidationResult.Failure($"Audience mismatch. Expected '{_settings.Audience}' but received '{receivedAudience}'.", "AUDIENCE_MISMATCH");
                }

                // 8. Validate Conditions Timing & Clock Skew
                var conditionsNode = assertionNode.SelectSingleNode("saml:Conditions", nsManager);
                if (conditionsNode != null)
                {
                    var notBeforeAttr = conditionsNode.Attributes?["NotBefore"]?.Value;
                    var notOnOrAfterAttr = conditionsNode.Attributes?["NotOnOrAfter"]?.Value;

                    DateTime utcNow = DateTime.UtcNow;
                    double skew = _settings.ClockSkewSeconds;

                    if (!string.IsNullOrEmpty(notBeforeAttr))
                    {
                        var notBefore = DateTime.Parse(notBeforeAttr).ToUniversalTime();
                        if (utcNow.AddSeconds(skew) < notBefore)
                        {
                            return SamlValidationResult.Failure($"Assertion is not valid yet. NotBefore: {notBefore}, CurrentTime: {utcNow}", "NOT_BEFORE_VIOLATION");
                        }
                    }

                    if (!string.IsNullOrEmpty(notOnOrAfterAttr))
                    {
                        var notOnOrAfter = DateTime.Parse(notOnOrAfterAttr).ToUniversalTime();
                        if (utcNow.AddSeconds(-skew) >= notOnOrAfter)
                        {
                            return SamlValidationResult.Failure($"Assertion has expired. NotOnOrAfter: {notOnOrAfter}, CurrentTime: {utcNow}", "EXPIRED_ASSERTION");
                        }

                        // 9. Replay Attack Prevention Check
                        var assertionIdAttr = assertionNode.Attributes?["ID"]?.Value;
                        if (string.IsNullOrEmpty(assertionIdAttr))
                        {
                            return SamlValidationResult.Failure("Assertion does not contain a unique ID.", "MISSING_ASSERTION_ID");
                        }

                        bool isReplay = await _replayDetector.IsReplayAsync(assertionIdAttr, notOnOrAfter);
                        if (isReplay)
                        {
                            return SamlValidationResult.Failure("SAML Assertion ID has already been used.", "REPLAY_ATTACK_DETECTED");
                        }
                    }
                }

                // 10. Extract Subject NameID
                var nameIdNode = assertionNode.SelectSingleNode("saml:Subject/saml:NameID", nsManager);
                if (nameIdNode == null)
                {
                    return SamlValidationResult.Failure("Assertion subject is missing NameID.", "MISSING_NAMEID");
                }

                var identity = new SamlUserIdentity
                {
                    NameId = nameIdNode.InnerText.Trim()
                };

                // 11. Extract claims / attributes
                var attributeNodes = assertionNode.SelectNodes("saml:AttributeStatement/saml:Attribute", nsManager);
                if (attributeNodes != null)
                {
                    foreach (XmlNode attrNode in attributeNodes)
                    {
                        var attrName = attrNode.Attributes?["Name"]?.Value;
                        if (string.IsNullOrEmpty(attrName)) continue;

                        var valNodes = attrNode.SelectNodes("saml:AttributeValue", nsManager);
                        var values = new List<string>();
                        if (valNodes != null)
                        {
                            foreach (XmlNode valNode in valNodes)
                            {
                                values.Add(valNode.InnerText.Trim());
                            }
                        }

                        identity.Attributes[attrName] = values;
                    }
                }

                // Extract email, first name, last name from mapped attribute names
                identity.Email = identity.GetAttributeValue(_settings.EmailClaimName);
                if (string.IsNullOrEmpty(identity.Email) && identity.NameId.Contains("@"))
                {
                    identity.Email = identity.NameId; // Fallback
                }
                identity.FirstName = identity.GetAttributeValue(_settings.FirstNameClaimName);
                identity.LastName = identity.GetAttributeValue(_settings.LastNameClaimName);

                _logger.LogInformation("SAML assertion validated successfully. NameID: '{NameID}'", identity.NameId);
                return SamlValidationResult.Success(identity);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error occurred during SAML assertion parsing.");
                return SamlValidationResult.Failure("Malformed SAML XML payload.", "MALFORMED_XML", ex);
            }
        }
    }
}
