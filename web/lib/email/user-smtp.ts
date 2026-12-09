import 'server-only';

import { createAdminClient } from '@/lib/supabase/admin';
import type { UserSmtpSettingsRow } from '@/lib/types/database';

import { decryptSecret, encryptSecret } from './crypto';
import { sendWithSmtpConfig, type SmtpConnectionConfig } from './smtp';

/**
 * Configuração SMTP por conta — sem nunca devolver a senha ao cliente.
 *
 * A tabela `user_smtp_settings` tem acesso direto revogado para `anon` e
 * `authenticated`: toda leitura e gravação passa por este módulo no servidor
 * usando `service_role`, depois de autenticar o usuário.
 */

export interface PublicSmtpSettings {
  configured: boolean;
  enabled: boolean;
  host: string;
  port: number;
  secure: boolean;
  username: string;
  fromEmail: string;
  recipientEmail: string;
  hasPassword: boolean;
  updatedAt: string | null;
}

export interface SaveSmtpInput {
  enabled: boolean;
  host: string;
  port: number;
  secure: boolean;
  username: string;
  password?: string;
  fromEmail?: string;
  recipientEmail?: string;
}

export interface ResolvedUserSmtp {
  config: SmtpConnectionConfig;
  recipientEmail: string | null;
}

export const EMPTY_PUBLIC_SMTP: PublicSmtpSettings = {
  configured: false,
  enabled: false,
  host: '',
  port: 587,
  secure: false,
  username: '',
  fromEmail: '',
  recipientEmail: '',
  hasPassword: false,
  updatedAt: null
};

const SIMPLE_EMAIL_PATTERN = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

function isMissingSmtpTable(error: unknown): boolean {
  const message =
    error instanceof Error
      ? error.message
      : typeof error === 'object' && error !== null && 'message' in error
        ? String((error as { message?: unknown }).message ?? '')
        : '';

  return (
    message.includes('user_smtp_settings') &&
    (message.includes('does not exist') || message.includes('schema cache') || message.includes('PGRST205'))
  );
}

function toPublic(row: UserSmtpSettingsRow | null): PublicSmtpSettings {
  if (!row) {
    return { ...EMPTY_PUBLIC_SMTP };
  }

  return {
    configured: true,
    enabled: row.enabled,
    host: row.host,
    port: row.port,
    secure: row.secure,
    username: row.username,
    fromEmail: row.from_email ?? '',
    recipientEmail: row.recipient_email ?? '',
    hasPassword: Boolean(row.password_encrypted),
    updatedAt: row.updated_at
  };
}

function validateInput(input: SaveSmtpInput, hasExistingPassword: boolean): string | null {
  const host = input.host.trim();
  const username = input.username.trim();
  const password = input.password ?? '';
  const fromEmail = input.fromEmail?.trim() ?? '';
  const recipientEmail = input.recipientEmail?.trim() ?? '';

  if (host.length === 0 || host.length > 255 || /\s/.test(host)) {
    return 'Informe um servidor SMTP válido (ex: smtp.gmail.com).';
  }

  if (!Number.isInteger(input.port) || input.port < 1 || input.port > 65535) {
    return 'A porta SMTP deve estar entre 1 e 65535 (ex: 587 ou 465).';
  }

  if (username.length === 0 || username.length > 255) {
    return 'Informe o usuário SMTP (normalmente seu e-mail).';
  }

  if (password.length === 0 && !hasExistingPassword) {
    return 'Informe a senha SMTP (no Gmail, use uma Senha de app).';
  }

  if (fromEmail.length > 0 && fromEmail.length > 255) {
    return 'O campo Remetente é muito longo.';
  }

  if (recipientEmail.length > 0 && !SIMPLE_EMAIL_PATTERN.test(recipientEmail)) {
    return 'Informe um e-mail de destinatário válido (ou deixe vazio para usar o e-mail da conta).';
  }

  return null;
}

export async function getUserSmtpSettings(userId: string): Promise<PublicSmtpSettings> {
  const supabase = createAdminClient();
  const { data, error } = await supabase
    .from('user_smtp_settings')
    .select('*')
    .eq('user_id', userId)
    .maybeSingle();

  if (error) {
    if (isMissingSmtpTable(error)) {
      return { ...EMPTY_PUBLIC_SMTP };
    }

    throw new Error(`Falha ao ler configuração SMTP: ${error.message}`);
  }

  return toPublic((data as UserSmtpSettingsRow | null) ?? null);
}

/**
 * Carrega em lote as configurações SMTP ativas dos usuários da rodada de alertas.
 * Se a migração 0004 ainda não tiver sido aplicada, devolve mapa vazio em vez
 * de derrubar a verificação de alertas.
 */
export async function getActiveUserSmtpMap(
  userIds: readonly string[]
): Promise<Map<string, ResolvedUserSmtp>> {
  const map = new Map<string, ResolvedUserSmtp>();

  if (userIds.length === 0) {
    return map;
  }

  const supabase = createAdminClient();
  const { data, error } = await supabase
    .from('user_smtp_settings')
    .select('*')
    .in('user_id', [...userIds])
    .eq('enabled', true);

  if (error) {
    if (isMissingSmtpTable(error)) {
      return map;
    }

    return map;
  }

  for (const row of (data ?? []) as UserSmtpSettingsRow[]) {
    if (!row.host || !row.username || !row.password_encrypted) {
      continue;
    }

    try {
      const pass = decryptSecret(row.password_encrypted);

      map.set(row.user_id, {
        config: {
          host: row.host,
          port: row.port,
          secure: row.secure,
          user: row.username,
          pass,
          from: row.from_email
        },
        recipientEmail: row.recipient_email?.trim() || null
      });
    } catch {
      // Senha corrompida ou chave rotacionada: ignora este registro sem derrubar os demais.
    }
  }

  return map;
}

export async function saveUserSmtpSettings(
  userId: string,
  input: SaveSmtpInput
): Promise<PublicSmtpSettings> {
  const supabase = createAdminClient();

  const { data: existingData, error: readError } = await supabase
    .from('user_smtp_settings')
    .select('password_encrypted')
    .eq('user_id', userId)
    .maybeSingle();

  if (readError) {
    if (isMissingSmtpTable(readError)) {
      throw new Error(
        'Tabela de SMTP ainda não foi criada no banco (aplique a migração 0004_smtp_and_alert_latch.sql).'
      );
    }

    throw new Error(`Falha ao consultar SMTP atual: ${readError.message}`);
  }

  const existingEncrypted = (existingData as { password_encrypted?: string } | null)?.password_encrypted ?? '';
  const validationError = validateInput(input, existingEncrypted.length > 0);

  if (validationError) {
    throw new Error(validationError);
  }

  const passwordEncrypted =
    input.password && input.password.length > 0
      ? encryptSecret(input.password)
      : existingEncrypted;

  const { data: saved, error: writeError } = await supabase
    .from('user_smtp_settings')
    .upsert(
      {
        user_id: userId,
        enabled: Boolean(input.enabled),
        host: input.host.trim(),
        port: Math.floor(input.port),
        secure: Boolean(input.secure),
        username: input.username.trim(),
        password_encrypted: passwordEncrypted,
        from_email: input.fromEmail?.trim() || null,
        recipient_email: input.recipientEmail?.trim() || null
      },
      { onConflict: 'user_id' }
    )
    .select('*')
    .single();

  if (writeError) {
    throw new Error(`Falha ao salvar configuração SMTP: ${writeError.message}`);
  }

  return toPublic(saved as UserSmtpSettingsRow);
}

export async function deleteUserSmtpSettings(userId: string): Promise<PublicSmtpSettings> {
  const supabase = createAdminClient();
  const { error } = await supabase
    .from('user_smtp_settings')
    .delete()
    .eq('user_id', userId);

  if (error && !isMissingSmtpTable(error)) {
    throw new Error(`Falha ao remover configuração SMTP: ${error.message}`);
  }

  return { ...EMPTY_PUBLIC_SMTP };
}

/**
 * Envia um e-mail de teste real. Aceita sobrescrever campos com o que o usuário
 * digitou no formulário (mesmo antes de clicar em Salvar); se a senha vier em
 * branco, reaproveita a senha já cifrada no banco.
 */
export async function sendTestUserSmtpEmail(
  userId: string,
  fallbackRecipient: string,
  override?: Partial<SaveSmtpInput>
): Promise<{ to: string }> {
  const supabase = createAdminClient();
  const { data: rowData, error: readError } = await supabase
    .from('user_smtp_settings')
    .select('*')
    .eq('user_id', userId)
    .maybeSingle();

  if (readError && !isMissingSmtpTable(readError)) {
    throw new Error(`Falha ao ler configuração SMTP: ${readError.message}`);
  }

  const existing = (rowData as UserSmtpSettingsRow | null) ?? null;

  const host = (override?.host ?? existing?.host ?? '').trim();
  const port = override?.port ?? existing?.port ?? 587;
  const secure = override?.secure ?? existing?.secure ?? false;
  const username = (override?.username ?? existing?.username ?? '').trim();
  const fromEmail = (override?.fromEmail ?? existing?.from_email ?? '').trim();
  const recipientInput = (override?.recipientEmail ?? existing?.recipient_email ?? '').trim();

  let password = override?.password ?? '';

  if (password.length === 0 && existing?.password_encrypted) {
    password = decryptSecret(existing.password_encrypted);
  }

  const validationError = validateInput(
    {
      enabled: true,
      host,
      port,
      secure,
      username,
      password,
      fromEmail,
      recipientEmail: recipientInput
    },
    false
  );

  if (validationError) {
    throw new Error(validationError);
  }

  const to = recipientInput || fallbackRecipient.trim();

  if (!to || !SIMPLE_EMAIL_PATTERN.test(to)) {
    throw new Error('Informe um e-mail de destinatário válido para o teste.');
  }

  const when = new Intl.DateTimeFormat('pt-BR', {
    dateStyle: 'short',
    timeStyle: 'short',
    timeZone: 'America/Sao_Paulo'
  }).format(new Date());

  await sendWithSmtpConfig(
    {
      host,
      port,
      secure,
      user: username,
      pass: password,
      from: fromEmail || null
    },
    {
      to,
      subject: 'Teste de SMTP — Bolsa Monitor',
      text: [
        'Seu servidor SMTP foi configurado corretamente no Bolsa Monitor.',
        '',
        `Servidor: ${host}:${port} (${secure ? 'SSL/TLS' : 'STARTTLS'})`,
        `Enviado em: ${when}`,
        '',
        'A partir de agora, quando um alerta de preço cruzar o valor definido, você também receberá o aviso por e-mail.'
      ].join('\n'),
      html: `
        <div style="font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', sans-serif; background:#0a0c0b; color:#e7efea; padding:24px; border-radius:10px;">
          <h2 style="margin:0 0 10px; color:#10b981; font-size:18px;">Bolsa Monitor — SMTP conectado</h2>
          <p style="margin:0 0 12px; color:#9ba9a3; font-size:14px; line-height:1.5;">
            Seu servidor SMTP respondeu corretamente. Quando um alerta de preço cruzar o alvo definido, você também receberá o aviso neste e-mail.
          </p>
          <p style="margin:0; color:#6c7a74; font-size:12px;">
            Servidor: ${host}:${port} (${secure ? 'SSL/TLS' : 'STARTTLS'}) · ${when}
          </p>
        </div>
      `.trim()
    }
  );

  return { to };
}
