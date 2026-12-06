'use client';

import { Bell, BellRing } from 'lucide-react';
import { useCallback, useSyncExternalStore, type ReactNode } from 'react';

import { Button } from '@/components/ui/button';
import {
  ALERT_NOTIFICATIONS_EVENT,
  areNotificationsActive,
  isNotificationSupported,
  readPermission,
  requestNotificationPermission,
  writeNotificationPreference
} from '@/lib/alerts/notification-preference';

/** Aviso de teste: prova que o sistema operacional está entregando. */
const TEST_COPY = {
  title: 'Bolsa Monitor — notificações ativas',
  body: 'É assim que você será avisado quando um alerta disparar.'
};

/**
 * O estado real vive fora do React (o navegador é quem manda na permissão),
 * então a leitura passa por `useSyncExternalStore` — e não por `useState` +
 * `useEffect`, que geraria render em cascata e divergência de hidratação.
 */
function subscribe(onChange: () => void): () => void {
  window.addEventListener(ALERT_NOTIFICATIONS_EVENT, onChange);
  window.addEventListener('focus', onChange);

  return () => {
    window.removeEventListener(ALERT_NOTIFICATIONS_EVENT, onChange);
    window.removeEventListener('focus', onChange);
  };
}

/**
 * Instantâneo como string: primitivo, portanto estável entre leituras.
 * Devolver um objeto novo a cada chamada faria o React re-renderizar sem parar.
 */
function getSnapshot(): string {
  return `${readPermission()}|${areNotificationsActive() ? 'on' : 'off'}`;
}

function getServerSnapshot(): string {
  return 'unsupported|off';
}

/**
 * Liga/desliga a notificação do navegador.
 *
 * O clique é obrigatório: `Notification.requestPermission()` só é aceito
 * dentro de um gesto do usuário, então nada aqui pode rodar no `useEffect`.
 *
 * A ordem importa — pedir permissão primeiro, gravar a preferência depois. Se o
 * usuário negar, a preferência continua desligada e o painel explica como
 * desbloquear no navegador (o site não pode perguntar de novo).
 */
export function NotificationToggle() {
  const snapshot = useSyncExternalStore(subscribe, getSnapshot, getServerSnapshot);
  const [permission, preference] = snapshot.split('|');
  const isEnabled = permission === 'granted' && preference === 'on';

  const enable = useCallback(async () => {
    const result = await requestNotificationPermission();

    if (result === 'granted') {
      // Gravar a preferência dispara `ALERT_NOTIFICATIONS_EVENT`, e o vigia
      // (e este painel) reagem na hora.
      writeNotificationPreference('on');
    }
  }, []);

  const disable = useCallback(() => {
    writeNotificationPreference('off');
  }, []);

  const preview = useCallback(() => {
    try {
      new window.Notification(TEST_COPY.title, {
        body: TEST_COPY.body,
        icon: '/icon.svg'
      });
    } catch {
      // Navegador que exige service worker: nada a fazer daqui.
    }
  }, []);

  if (permission === 'unsupported' || !isNotificationSupported()) {
    return (
      <NotificationRow
        icon={<Bell className="size-4 shrink-0 text-ink-faint" aria-hidden="true" />}
        title="Notificação no navegador"
        description="Este navegador não oferece notificações do sistema. Os disparos continuam no histórico abaixo."
      />
    );
  }

  if (permission === 'denied') {
    return (
      <NotificationRow
        icon={<Bell className="size-4 shrink-0 text-down" aria-hidden="true" />}
        title="Notificação no navegador bloqueada"
        description="O navegador não permite mais perguntar. Libere as notificações para este site nas configurações do navegador e recarregue a página."
      />
    );
  }

  return (
    <NotificationRow
      icon={
        isEnabled ? (
          <BellRing className="size-4 shrink-0 text-up" aria-hidden="true" />
        ) : (
          <Bell className="size-4 shrink-0 text-ink-muted" aria-hidden="true" />
        )
      }
      title="Notificação no navegador"
      description={
        isEnabled
          ? 'Ativada. Com esta aba aberta, cada alerta disparado vira um aviso do sistema.'
          : 'Receba um aviso do sistema quando um alerta disparar, sem precisar olhar a tela.'
      }
      action={
        isEnabled ? (
          <div className="flex items-center gap-1.5">
            <Button variant="secondary" size="sm" onClick={preview}>
              Testar
            </Button>
            <Button variant="ghost" size="sm" onClick={disable}>
              Desativar
            </Button>
          </div>
        ) : (
          <Button size="sm" onClick={() => void enable()}>
            <Bell className="size-3.5" aria-hidden="true" />
            Ativar notificações
          </Button>
        )
      }
    />
  );
}

interface NotificationRowProps {
  icon: ReactNode;
  title: string;
  description: string;
  action?: ReactNode;
}

/** Mesmo formato dos demais avisos da tela (borda + superfície). */
function NotificationRow({ icon, title, description, action }: NotificationRowProps) {
  return (
    <section className="flex flex-wrap items-start gap-3 rounded-[10px] border border-line bg-surface-2 px-4 py-3">
      <span className="mt-0.5">{icon}</span>

      <div className="min-w-0 flex-1">
        <p className="text-xs font-medium text-ink">{title}</p>
        <p className="mt-0.5 text-xs leading-relaxed text-ink-muted">{description}</p>
      </div>

      {action ? <div className="shrink-0">{action}</div> : null}
    </section>
  );
}
