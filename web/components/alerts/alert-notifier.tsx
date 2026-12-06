'use client';

import { useRouter } from 'next/navigation';
import { useEffect } from 'react';

import {
  ALERT_NOTIFICATION_POLL_MS,
  alertNotificationCopy,
  type RecentAlertEvent
} from '@/lib/alerts/notifications';
import {
  ALERT_NOTIFICATIONS_EVENT,
  areNotificationsActive
} from '@/lib/alerts/notification-preference';

/**
 * Vigia de alertas: transforma disparo do servidor em notificação do sistema.
 *
 * Vive no layout do app (não só na tela de alertas) para avisar quem está no
 * Painel ou no Mercado. Regras que sustentam o comportamento:
 *
 *  - **nada de histórico**: a primeira consulta só grava a marca do horário do
 *    servidor; o que aconteceu antes de a aba abrir não vira notificação;
 *  - **sem repetição**: os ids já mostrados ficam em `localStorage` e são
 *    descontados — recarregar a página não repete o aviso;
 *  - **aba em segundo plano não faz sentido consultar?** Faz: é justamente
 *    quando a notificação do sistema é útil. Ao esconder a aba o timer para
 *    (o navegador estrangula `setInterval`) e volta ao ficar visível.
 */

const LAST_SEEN_KEY = 'bm-alert-notifications-last-seen';
const NOTIFIED_IDS_KEY = 'bm-alert-notifications-ids';
const MAX_REMEMBERED_IDS = 60;
const NOTIFICATION_ICON = '/icon.svg';
const ALERTS_PATH = '/alertas';

interface RecentPayload {
  events?: RecentAlertEvent[];
  serverTime?: string;
}

function readLastSeen(): string | null {
  try {
    return window.localStorage.getItem(LAST_SEEN_KEY);
  } catch {
    return null;
  }
}

function writeLastSeen(iso: string): void {
  try {
    window.localStorage.setItem(LAST_SEEN_KEY, iso);
  } catch {
    // Sem storage: a próxima consulta repete a mesma janela. Inofensivo.
  }
}

function readNotifiedIds(): string[] {
  try {
    const raw = window.localStorage.getItem(NOTIFIED_IDS_KEY);

    if (!raw) {
      return [];
    }

    const parsed: unknown = JSON.parse(raw);

    return Array.isArray(parsed) ? parsed.filter((id): id is string => typeof id === 'string') : [];
  } catch {
    return [];
  }
}

function rememberNotified(id: string): void {
  try {
    const ids = [...readNotifiedIds().filter((value) => value !== id), id];

    window.localStorage.setItem(
      NOTIFIED_IDS_KEY,
      JSON.stringify(ids.slice(-MAX_REMEMBERED_IDS))
    );
  } catch {
    // Sem storage: no máximo o aviso aparece duas vezes na mesma sessão.
  }
}

/** Do mais antigo para o mais novo: a notificação mais recente fica por cima. */
function oldestFirst(left: RecentAlertEvent, right: RecentAlertEvent): number {
  return Date.parse(left.created_at) - Date.parse(right.created_at);
}

function newestCreatedAt(events: RecentAlertEvent[]): string | null {
  let newest: string | null = null;

  for (const event of events) {
    if (newest === null || Date.parse(event.created_at) > Date.parse(newest)) {
      newest = event.created_at;
    }
  }

  return newest;
}

function showNotification(event: RecentAlertEvent, openAlerts: () => void): void {
  const copy = alertNotificationCopy(event);

  try {
    const notification = new window.Notification(copy.title, {
      body: copy.body,
      icon: NOTIFICATION_ICON,
      // `tag` agrupa por disparo: dois eventos do mesmo id não empilham.
      tag: event.id
    });

    notification.onclick = () => {
      window.focus();
      openAlerts();
      notification.close();
    };
  } catch {
    // Navegadores que exigem Service Worker (Chrome no Android) lançam aqui.
    // Falhar em silêncio é melhor do que quebrar a página do usuário.
  }
}

export function AlertNotifier() {
  const router = useRouter();

  useEffect(() => {
    if (typeof window === 'undefined' || !('Notification' in window)) {
      return;
    }

    // Clique na notificação leva para a tela de alertas sem recarregar o app.
    const openAlerts = () => router.push(ALERTS_PATH);

    let timer: ReturnType<typeof setInterval> | null = null;
    let inFlight = false;
    let disposed = false;
    /** Ligado quando o usuário ativa os avisos: a próxima consulta só marca hora. */
    let baselinePending = false;

    const poll = async () => {
      if (inFlight || disposed) {
        return;
      }

      inFlight = true;

      try {
        const lastSeen = readLastSeen();
        const params = new URLSearchParams();

        if (lastSeen) {
          params.set('since', lastSeen);
        }

        const response = await fetch(`/api/alerts/recent?${params.toString()}`, {
          cache: 'no-store',
          credentials: 'same-origin'
        });

        if (!response.ok) {
          return;
        }

        const payload = (await response.json()) as RecentPayload;
        const events = payload.events ?? [];
        const serverTime = payload.serverTime ?? new Date().toISOString();

        if (lastSeen === null || baselinePending) {
          // Primeira consulta (ou recém-ativado): o passado não vira aviso.
          baselinePending = false;
          writeLastSeen(serverTime);

          return;
        }

        if (events.length === 0) {
          return;
        }

        const known = new Set(readNotifiedIds());
        const fresh = events.filter((event) => !known.has(event.id)).sort(oldestFirst);

        for (const event of fresh) {
          showNotification(event, openAlerts);
          rememberNotified(event.id);
        }

        const newest = newestCreatedAt(events);

        if (newest) {
          writeLastSeen(newest);
        }
      } catch {
        // Rede caiu ou aba fechando: a próxima rodada tenta de novo.
      } finally {
        inFlight = false;
      }
    };

    const start = () => {
      if (timer !== null) {
        return;
      }

      void poll();
      timer = setInterval(() => void poll(), ALERT_NOTIFICATION_POLL_MS);
    };

    const stop = () => {
      if (timer !== null) {
        clearInterval(timer);
        timer = null;
      }
    };

    /**
     * Só consulta com permissão concedida e preferência ligada: sem isso a rota
     * seria uma ida ao servidor por minuto para nada.
     */
    const sync = () => {
      if (areNotificationsActive() && document.visibilityState === 'visible') {
        start();
      } else {
        stop();
      }
    };

    const handlePreferenceChange = () => {
      // Reativar não deve despejar tudo o que aconteceu enquanto estava desligado.
      baselinePending = areNotificationsActive();
      sync();
    };

    const handleVisibility = () => {
      sync();
    };

    sync();

    window.addEventListener(ALERT_NOTIFICATIONS_EVENT, handlePreferenceChange);
    document.addEventListener('visibilitychange', handleVisibility);

    return () => {
      disposed = true;
      stop();
      window.removeEventListener(ALERT_NOTIFICATIONS_EVENT, handlePreferenceChange);
      document.removeEventListener('visibilitychange', handleVisibility);
    };
  }, [router]);

  return null;
}
