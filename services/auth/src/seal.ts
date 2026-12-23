const encoder = new TextEncoder();

function toBase64Url(bytes: Uint8Array): string {
  return btoa(String.fromCharCode(...bytes)).replaceAll('+', '-').replaceAll('/', '_').replaceAll('=', '');
}

function fromBase64Url(text: string): Uint8Array<ArrayBuffer> {
  return Uint8Array.from(atob(text.replaceAll('-', '+').replaceAll('_', '/')), character => character.charCodeAt(0));
}

export function randomText(): string {
  return toBase64Url(crypto.getRandomValues(new Uint8Array(32)));
}

export async function sha256(text: string): Promise<string> {
  return toBase64Url(new Uint8Array(await crypto.subtle.digest('SHA-256', encoder.encode(text))));
}

function parseKeys(keys: string): [id: string, key: string][] {
  return keys.split(',').map(pair => {
    const [, id, key] = /^\s*(\w{1,8}):([\w-]{43})\s*$/.exec(pair) ?? [];
    if (!id || !key) {
      // The message must not repeat the pair, which may hold a key.
      throw new Error('COOKIE_KEYS is not a list of id:key pairs with keys of 32 bytes in base64url.');
    }
    return [id, key];
  });
}

function importKey(key: string): Promise<CryptoKey> {
  return crypto.subtle.importKey('raw', fromBase64Url(key), 'AES-GCM', false, ['encrypt', 'decrypt']);
}

/** Encrypts a value for the cookie of this name, as `key id.iv.ciphertext`. */
export async function seal(value: unknown, name: string, keys: string): Promise<string> {
  const [id, key] = parseKeys(keys)[0]!;
  const iv = crypto.getRandomValues(new Uint8Array(12));
  // The name is authenticated with the value, so the value of one cookie is refused in another.
  const sealed = await crypto.subtle.encrypt(
    { name: 'AES-GCM', iv, additionalData: encoder.encode(name) }, await importKey(key), encoder.encode(JSON.stringify(value)));
  return `${id}.${toBase64Url(iv)}.${toBase64Url(new Uint8Array(sealed))}`;
}

/** The sealed value, or null when it was not sealed here for this cookie with a key still in use. */
export async function open<T>(text: string | undefined, name: string, keys: string): Promise<T | null> {
  const [id, iv, sealed] = text?.split('.') ?? [];
  const key = parseKeys(keys).find(pair => pair[0] === id)?.[1];
  if (!key || !iv || !sealed) {
    return null;
  }
  const imported = await importKey(key);
  try {
    const plain = await crypto.subtle.decrypt(
      { name: 'AES-GCM', iv: fromBase64Url(iv), additionalData: encoder.encode(name) }, imported, fromBase64Url(sealed));
    return JSON.parse(new TextDecoder().decode(plain)) as T;
  } catch {
    // Changed on the way: the same as no cookie.
    return null;
  }
}
