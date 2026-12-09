'use client';

import { CheckCircle2, Loader2, Mail, Send, Trash2 } from 'lucide-react';
import { useState, useTransition } from 'react';

import { deleteSmtpAction, saveSmtpAction, testSmtpAction } from '@/app/actions/smtp';
import { Alert } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Field, Input } from '@/components/ui/input';
import type { PublicSmtpSettings } from '@/lib/email/user-smtp';

interface SmtpSettingsCardProps {
  initial: PublicSmtpSettings;
  accountEmail: string;
}

export function SmtpSettingsCard({ initial, accountEmail }: SmtpSettingsCardProps) {
  const [configured, setConfigured] = useState(initial.configured);
  const [hasPassword, setHasPassword] = useState(initial.hasPassword);
  const [enabled, setEnabled] = useState(initial.configured ? initial.enabled : true);
  const [host, setHost] = useState(initial.host);
  const [port, setPort] = useState(String(initial.port || 587));
  const [secure, setSecure] = useState(initial.secure);
  const [username, setUsername] = useState(initial.username);
  const [password, setPassword] = useState('');
  const [fromEmail, setFromEmail] = useState(initial.fromEmail);
  const [recipientEmail, setRecipientEmail] = useState(initial.recipientEmail);

  const [feedback, setFeedback] = useState<{ tone: 'success' | 'error'; message: string } | null>(
    null
  );
  const [activeAction, setActiveAction] = useState<'save' | 'test' | 'delete' | null>(null);
  const [isPending, startTransition] = useTransition();

  function buildFormData(): FormData {
    const data = new FormData();
    data.set('enabled', enabled ? 'true' : 'false');
    data.set('host', host);
    data.set('port', port);
    data.set('secure', secure ? 'true' : 'false');
    data.set('username', username);
    data.set('password', password);
    data.set('from_email', fromEmail);
    data.set('recipient_email', recipientEmail);
    return data;
  }

  function applySaved(next: PublicSmtpSettings) {
    setConfigured(next.configured);
    setHasPassword(next.hasPassword);
    setEnabled(next.configured ? next.enabled : true);
    setHost(next.host);
    setPort(String(next.port || 587));
    setSecure(next.secure);
    setUsername(next.username);
    setPassword('');
    setFromEmail(next.fromEmail);
    setRecipientEmail(next.recipientEmail);
  }

  function handleSave(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setFeedback(null);
    setActiveAction('save');

    startTransition(async () => {
      const result = await saveSmtpAction(buildFormData());
      if (result.smtp) {
        applySaved(result.smtp);
      }
      setFeedback({ tone: result.ok ? 'success' : 'error', message: result.message });
      setActiveAction(null);
    });
  }

  function handleTest() {
    setFeedback(null);
    setActiveAction('test');

    startTransition(async () => {
      const result = await testSmtpAction(buildFormData());
      setFeedback({ tone: result.ok ? 'success' : 'error', message: result.message });
      setActiveAction(null);
    });
  }

  function handleDelete() {
    setFeedback(null);
    setActiveAction('delete');

    startTransition(async () => {
      const result = await deleteSmtpAction();
      if (result.smtp) {
        applySaved(result.smtp);
      }
      setFeedback({ tone: result.ok ? 'success' : 'error', message: result.message });
      setActiveAction(null);
    });
  }

  const statusLabel = !configured ? 'Não configurado' : enabled ? 'Ativo' : 'Pausado';

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-2 rounded-[8px] border border-line bg-canvas px-3.5 py-2.5 text-xs">
        <span className="inline-flex items-center gap-2 text-ink-muted">
          <Mail className="size-3.5 text-ink-faint" aria-hidden="true" />
          Quando ativo, todo alerta disparado envia notificação e também um e-mail pelo seu SMTP.
        </span>
        <span
          className={
            configured && enabled
              ? 'inline-flex items-center gap-1 rounded-full bg-up/15 px-2 py-0.5 text-[10px] font-medium uppercase tracking-wide text-up'
              : 'rounded-full border border-line px-2 py-0.5 text-[10px] uppercase tracking-wide text-ink-faint'
          }
        >
          {configured && enabled ? (
            <CheckCircle2 className="size-2.5" aria-hidden="true" />
          ) : null}
          {statusLabel}
        </span>
      </div>

      {feedback ? (
        <Alert tone={feedback.tone}>{feedback.message}</Alert>
      ) : null}

      <form onSubmit={handleSave} className="space-y-4" noValidate>
        <div className="grid grid-cols-1 gap-4 sm:grid-cols-[1.6fr_0.7fr]">
          <Field label="Servidor SMTP (host)" htmlFor="smtp_host">
            <Input
              id="smtp_host"
              name="host"
              value={host}
              onChange={(event) => setHost(event.target.value)}
              placeholder="smtp.gmail.com"
              autoComplete="off"
              spellCheck={false}
            />
          </Field>

          <Field label="Porta" htmlFor="smtp_port">
            <Input
              id="smtp_port"
              name="port"
              type="number"
              min={1}
              max={65535}
              value={port}
              onChange={(event) => setPort(event.target.value)}
              placeholder="587"
            />
          </Field>
        </div>

        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
          <Field label="Usuário SMTP" htmlFor="smtp_user">
            <Input
              id="smtp_user"
              name="username"
              value={username}
              onChange={(event) => setUsername(event.target.value)}
              placeholder={accountEmail || 'seuemail@gmail.com'}
              autoComplete="username"
              spellCheck={false}
            />
          </Field>

          <Field
            label="Senha / Senha de app"
            htmlFor="smtp_pass"
            hint={
              hasPassword
                ? 'Senha já salva com criptografia. Deixe em branco para manter a atual.'
                : 'No Gmail, gere uma Senha de app em Conta Google → Segurança.'
            }
          >
            <Input
              id="smtp_pass"
              name="password"
              type="password"
              value={password}
              onChange={(event) => setPassword(event.target.value)}
              placeholder={hasPassword ? '•••••••••••• (mantida)' : 'xxxx xxxx xxxx xxxx'}
              autoComplete="new-password"
            />
          </Field>
        </div>

        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
          <Field
            label="Remetente (opcional)"
            htmlFor="smtp_from"
            hint="Padrão: Bolsa Monitor <usuário>"
          >
            <Input
              id="smtp_from"
              name="from_email"
              value={fromEmail}
              onChange={(event) => setFromEmail(event.target.value)}
              placeholder="Bolsa Monitor <seuemail@gmail.com>"
              autoComplete="off"
            />
          </Field>

          <Field
            label="E-mail de destino (opcional)"
            htmlFor="smtp_recipient"
            hint={`Padrão: ${accountEmail || 'e-mail da sua conta'}`}
          >
            <Input
              id="smtp_recipient"
              name="recipient_email"
              type="email"
              value={recipientEmail}
              onChange={(event) => setRecipientEmail(event.target.value)}
              placeholder={accountEmail || 'destino@exemplo.com'}
              autoComplete="email"
            />
          </Field>
        </div>

        <div className="flex flex-col gap-2.5 pt-1 text-xs text-ink-muted">
          <label className="inline-flex cursor-pointer items-center gap-2">
            <input
              type="checkbox"
              checked={secure}
              onChange={(event) => setSecure(event.target.checked)}
              className="size-3.5 accent-up"
            />
            <span>Usar SSL/TLS direto (marque para porta 465; desmarque para STARTTLS na 587)</span>
          </label>

          <label className="inline-flex cursor-pointer items-center gap-2 text-ink">
            <input
              type="checkbox"
              checked={enabled}
              onChange={(event) => setEnabled(event.target.checked)}
              className="size-3.5 accent-up"
            />
            <span>Enviar e-mail automaticamente quando um alerta de preço disparar</span>
          </label>
        </div>

        <div className="flex flex-wrap items-center gap-2 pt-1">
          <Button type="submit" disabled={isPending}>
            {isPending && activeAction === 'save' ? (
              <>
                <Loader2 className="size-4 animate-spin" aria-hidden="true" />
                Salvando…
              </>
            ) : (
              'Salvar SMTP'
            )}
          </Button>

          <Button type="button" variant="secondary" disabled={isPending} onClick={handleTest}>
            {isPending && activeAction === 'test' ? (
              <>
                <Loader2 className="size-4 animate-spin" aria-hidden="true" />
                Enviando teste…
              </>
            ) : (
              <>
                <Send className="size-3.5" aria-hidden="true" />
                Testar envio
              </>
            )}
          </Button>

          {configured ? (
            <Button type="button" variant="danger" disabled={isPending} onClick={handleDelete}>
              {isPending && activeAction === 'delete' ? (
                <>
                  <Loader2 className="size-4 animate-spin" aria-hidden="true" />
                  Removendo…
                </>
              ) : (
                <>
                  <Trash2 className="size-3.5" aria-hidden="true" />
                  Remover
                </>
              )}
            </Button>
          ) : null}
        </div>
      </form>
    </div>
  );
}
