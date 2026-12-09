'use server';

import { revalidatePath } from 'next/cache';

import {
  deleteUserSmtpSettings,
  saveUserSmtpSettings,
  sendTestUserSmtpEmail,
  type PublicSmtpSettings,
  type SaveSmtpInput
} from '@/lib/email/user-smtp';
import { createClient } from '@/lib/supabase/server';

export interface SmtpActionResult {
  ok: boolean;
  message: string;
  smtp?: PublicSmtpSettings;
}

function readString(formData: FormData, key: string): string {
  const value = formData.get(key);

  return typeof value === 'string' ? value.trim() : '';
}

function readRawString(formData: FormData, key: string): string {
  const value = formData.get(key);

  return typeof value === 'string' ? value : '';
}

function parseFormInput(formData: FormData): SaveSmtpInput {
  const portRaw = readString(formData, 'port');
  const parsedPort = Number.parseInt(portRaw, 10);

  return {
    enabled: formData.get('enabled') === 'on' || formData.get('enabled') === 'true',
    host: readString(formData, 'host'),
    port: Number.isFinite(parsedPort) ? parsedPort : 587,
    secure: formData.get('secure') === 'on' || formData.get('secure') === 'true',
    username: readString(formData, 'username'),
    password: readRawString(formData, 'password'),
    fromEmail: readString(formData, 'from_email'),
    recipientEmail: readString(formData, 'recipient_email')
  };
}

function revalidateSmtpViews() {
  revalidatePath('/configuracoes');
  revalidatePath('/alertas');
}

export async function saveSmtpAction(formData: FormData): Promise<SmtpActionResult> {
  const supabase = await createClient();
  const {
    data: { user }
  } = await supabase.auth.getUser();

  if (!user) {
    return { ok: false, message: 'Sessão expirada. Entre novamente.' };
  }

  try {
    const smtp = await saveUserSmtpSettings(user.id, parseFormInput(formData));

    revalidateSmtpViews();

    return {
      ok: true,
      message: smtp.enabled
        ? 'Configuração SMTP salva. Os alertas agora também enviam e-mail.'
        : 'Configuração SMTP salva (envio pausado).',
      smtp
    };
  } catch (error) {
    return {
      ok: false,
      message: error instanceof Error ? error.message : 'Não foi possível salvar o SMTP.'
    };
  }
}

export async function testSmtpAction(formData: FormData): Promise<SmtpActionResult> {
  const supabase = await createClient();
  const {
    data: { user }
  } = await supabase.auth.getUser();

  if (!user) {
    return { ok: false, message: 'Sessão expirada. Entre novamente.' };
  }

  try {
    const input = parseFormInput(formData);
    const { to } = await sendTestUserSmtpEmail(user.id, user.email ?? '', {
      host: input.host || undefined,
      port: input.port,
      secure: input.secure,
      username: input.username || undefined,
      password: input.password || undefined,
      fromEmail: input.fromEmail,
      recipientEmail: input.recipientEmail
    });

    return {
      ok: true,
      message: `E-mail de teste enviado para ${to}. Confira sua caixa de entrada.`
    };
  } catch (error) {
    return {
      ok: false,
      message: error instanceof Error ? error.message : 'Falha ao enviar o e-mail de teste.'
    };
  }
}

export async function deleteSmtpAction(): Promise<SmtpActionResult> {
  const supabase = await createClient();
  const {
    data: { user }
  } = await supabase.auth.getUser();

  if (!user) {
    return { ok: false, message: 'Sessão expirada. Entre novamente.' };
  }

  try {
    const smtp = await deleteUserSmtpSettings(user.id);

    revalidateSmtpViews();

    return {
      ok: true,
      message: 'Configuração SMTP removida.',
      smtp
    };
  } catch (error) {
    return {
      ok: false,
      message: error instanceof Error ? error.message : 'Não foi possível remover o SMTP.'
    };
  }
}
