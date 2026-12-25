export function isPasskeySupportedClient() {
  return Boolean(window.isSecureContext && window.PublicKeyCredential && navigator.credentials);
}

function base64UrlToUint8Array(base64Url) {
  const padded = String(base64Url || '')
    .replaceAll('-', '+')
    .replaceAll('_', '/')
    .padEnd(Math.ceil((base64Url?.length || 0) / 4) * 4, '=');
  const binary = atob(padded);
  const bytes = new Uint8Array(binary.length);
  for (let i = 0; i < binary.length; i += 1) {
    bytes[i] = binary.charCodeAt(i);
  }
  return bytes;
}

function bufferToBase64Url(buffer) {
  const bytes = buffer instanceof Uint8Array ? buffer : new Uint8Array(buffer);
  let binary = '';
  for (let i = 0; i < bytes.length; i += 1) {
    binary += String.fromCharCode(bytes[i]);
  }
  return btoa(binary).replaceAll('+', '-').replaceAll('/', '_').replaceAll('=', '');
}

export async function createPasskeyCredentialClient(optionsData) {
  const publicKey = {
    challenge: base64UrlToUint8Array(optionsData.challenge),
    rp: optionsData.rp,
    user: {
      id: base64UrlToUint8Array(optionsData.user.id),
      name: optionsData.user.name,
      displayName: optionsData.user.displayName
    },
    pubKeyCredParams: optionsData.pubKeyCredParams,
    timeout: optionsData.timeout || 60000,
    attestation: optionsData.attestation || 'none',
    excludeCredentials: (optionsData.excludeCredentials || []).map((item) => ({
      type: item.type || 'public-key',
      id: base64UrlToUint8Array(item.id)
    })),
    authenticatorSelection: optionsData.authenticatorSelection
  };

  const credential = await navigator.credentials.create({ publicKey });
  if (!credential) {
    throw new Error('PASSKEY_CANCELLED');
  }

  return {
    id: credential.id,
    rawId: bufferToBase64Url(credential.rawId),
    response: {
      clientDataJSON: bufferToBase64Url(credential.response.clientDataJSON),
      attestationObject: bufferToBase64Url(credential.response.attestationObject)
    }
  };
}

export async function getPasskeyAssertionClient(optionsData) {
  const publicKey = {
    challenge: base64UrlToUint8Array(optionsData.challenge),
    rpId: optionsData.rpId,
    timeout: optionsData.timeout || 60000,
    userVerification: optionsData.userVerification || 'preferred',
    allowCredentials: (optionsData.allowCredentials || []).map((item) => ({
      type: item.type || 'public-key',
      id: base64UrlToUint8Array(item.id)
    }))
  };

  const credential = await navigator.credentials.get({ publicKey });
  if (!credential) {
    throw new Error('PASSKEY_CANCELLED');
  }

  return {
    id: credential.id,
    rawId: bufferToBase64Url(credential.rawId),
    response: {
      clientDataJSON: bufferToBase64Url(credential.response.clientDataJSON),
      authenticatorData: bufferToBase64Url(credential.response.authenticatorData),
      signature: bufferToBase64Url(credential.response.signature),
      userHandle: credential.response.userHandle
        ? bufferToBase64Url(credential.response.userHandle)
        : null
    }
  };
}
