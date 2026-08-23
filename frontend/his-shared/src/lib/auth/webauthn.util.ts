/** Browser <-> Fido2NetLib wire-format conversions -- everything crossing the API is base64url, everything the WebAuthn API touches is ArrayBuffer/Uint8Array. */

function base64UrlToBuffer(base64Url: string): ArrayBuffer {
  const base64 = base64Url.replace(/-/g, '+').replace(/_/g, '/');
  const padded = base64.padEnd(base64.length + ((4 - (base64.length % 4)) % 4), '=');
  const binary = atob(padded);
  const bytes = new Uint8Array(binary.length);

  for (let i = 0; i < binary.length; i++) {
    bytes[i] = binary.charCodeAt(i);
  }

  return bytes.buffer;
}

function bufferToBase64Url(buffer: ArrayBuffer): string {
  const bytes = new Uint8Array(buffer);
  let binary = '';

  for (const byte of bytes) {
    binary += String.fromCharCode(byte);
  }

  return btoa(binary).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
}

interface RawCredentialDescriptor {
  id: string;
  type: string;
  transports?: string[];
}

function toCredentialDescriptors(descriptors: readonly RawCredentialDescriptor[] | undefined): PublicKeyCredentialDescriptor[] {
  return (descriptors ?? []).map((d) => ({
    id: base64UrlToBuffer(d.id),
    type: 'public-key',
    transports: d.transports as AuthenticatorTransport[] | undefined,
  }));
}

/** The server's CredentialCreateOptions JSON (already parsed by HttpClient) -> real navigator.credentials.create() options. */
export function toCredentialCreationOptions(options: Record<string, unknown>): CredentialCreationOptions {
  const o = options as {
    rp: { id: string; name: string };
    user: { id: string; name: string; displayName: string };
    challenge: string;
    pubKeyCredParams: { type: string; alg: number }[];
    timeout?: number;
    excludeCredentials?: RawCredentialDescriptor[];
    authenticatorSelection?: AuthenticatorSelectionCriteria;
    attestation?: AttestationConveyancePreference;
  };

  return {
    publicKey: {
      rp: o.rp,
      user: { id: base64UrlToBuffer(o.user.id), name: o.user.name, displayName: o.user.displayName },
      challenge: base64UrlToBuffer(o.challenge),
      pubKeyCredParams: o.pubKeyCredParams as PublicKeyCredentialParameters[],
      timeout: o.timeout,
      excludeCredentials: toCredentialDescriptors(o.excludeCredentials),
      authenticatorSelection: o.authenticatorSelection,
      attestation: o.attestation,
    },
  };
}

/** The server's AssertionOptions JSON (already parsed by HttpClient) -> real navigator.credentials.get() options. */
export function toCredentialRequestOptions(options: Record<string, unknown>): CredentialRequestOptions {
  const o = options as {
    challenge: string;
    timeout?: number;
    rpId?: string;
    allowCredentials?: RawCredentialDescriptor[];
    userVerification?: UserVerificationRequirement;
  };

  return {
    publicKey: {
      challenge: base64UrlToBuffer(o.challenge),
      timeout: o.timeout,
      rpId: o.rpId,
      allowCredentials: toCredentialDescriptors(o.allowCredentials),
      userVerification: o.userVerification,
    },
  };
}

/** A freshly created PublicKeyCredential -> the raw JSON string Fido2NetLib's AuthenticatorAttestationRawResponse expects. */
export function attestationCredentialToJson(credential: PublicKeyCredential): string {
  const response = credential.response as AuthenticatorAttestationResponse;

  return JSON.stringify({
    id: credential.id,
    rawId: bufferToBase64Url(credential.rawId),
    type: credential.type,
    response: {
      clientDataJSON: bufferToBase64Url(response.clientDataJSON),
      attestationObject: bufferToBase64Url(response.attestationObject),
    },
    clientExtensionResults: credential.getClientExtensionResults(),
  });
}

/** A freshly obtained PublicKeyCredential -> the raw JSON string Fido2NetLib's AuthenticatorAssertionRawResponse expects. */
export function assertionCredentialToJson(credential: PublicKeyCredential): string {
  const response = credential.response as AuthenticatorAssertionResponse;

  return JSON.stringify({
    id: credential.id,
    rawId: bufferToBase64Url(credential.rawId),
    type: credential.type,
    response: {
      clientDataJSON: bufferToBase64Url(response.clientDataJSON),
      authenticatorData: bufferToBase64Url(response.authenticatorData),
      signature: bufferToBase64Url(response.signature),
      userHandle: response.userHandle ? bufferToBase64Url(response.userHandle) : null,
    },
    clientExtensionResults: credential.getClientExtensionResults(),
  });
}
