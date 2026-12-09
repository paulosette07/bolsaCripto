import 'server-only';

import { createCipheriv, createDecipheriv, createHash, randomBytes } from 'node:crypto';

/**
 * Criptografia simétrica (AES-256-GCM) para guardar senhas SMTP no banco sem
 * jamais persistir texto plano.
 *
 * A chave deriva de `SMTP_ENCRYPTION_KEY` (quando definida) ou, por padrão, da
 * `SUPABASE_SERVICE_ROLE_KEY` — que já existe em produção na Vercel e nunca sai
 * do servidor.
 */
const ALGORITHM = 'aes-256-gcm';
const IV_BYTES = 12;
const PREFIX = 'v1';

function deriveKey(): Buffer {
  const secret =
    process.env.SMTP_ENCRYPTION_KEY?.trim() ||
    process.env.SUPABASE_SERVICE_ROLE_KEY?.trim() ||
    '';

  if (secret.length === 0) {
    throw new Error(
      'Chave de criptografia indisponível no servidor (defina SMTP_ENCRYPTION_KEY ou SUPABASE_SERVICE_ROLE_KEY).'
    );
  }

  return createHash('sha256').update(`bolsa-monitor:smtp:v1:${secret}`).digest();
}

export function encryptSecret(plaintext: string): string {
  const key = deriveKey();
  const iv = randomBytes(IV_BYTES);
  const cipher = createCipheriv(ALGORITHM, key, iv);

  const encrypted = Buffer.concat([cipher.update(plaintext, 'utf8'), cipher.final()]);
  const tag = cipher.getAuthTag();

  return `${PREFIX}:${iv.toString('base64url')}:${tag.toString('base64url')}:${encrypted.toString('base64url')}`;
}

export function decryptSecret(payload: string): string {
  const [version, ivPart, tagPart, cipherPart, extra] = payload.split(':');

  if (version !== PREFIX || !ivPart || !tagPart || !cipherPart || extra !== undefined) {
    throw new Error('Credencial SMTP armazenada em formato inválido. Salve a senha novamente.');
  }

  const key = deriveKey();
  const iv = Buffer.from(ivPart, 'base64url');
  const tag = Buffer.from(tagPart, 'base64url');
  const ciphertext = Buffer.from(cipherPart, 'base64url');

  const decipher = createDecipheriv(ALGORITHM, key, iv);
  decipher.setAuthTag(tag);

  return Buffer.concat([decipher.update(ciphertext), decipher.final()]).toString('utf8');
}
