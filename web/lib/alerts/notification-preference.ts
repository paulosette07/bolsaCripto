/**
 * Preferência de notificação no navegador.
 *
 * Duas coisas independentes decidem se um aviso aparece: a **permissão** dada
 * ao site (só o navegador manda, e só o usuário muda) e a **preferência** do
 * app, guardada em `localStorage`. Separar as duas permite desligar o aviso sem
 * revogar a permissão — e evita pedir permissão de novo a cada visita.
 *
 * Todas as funções toleram `localStorage` indisponível (modo privado, política
 * de cookies): nesse caso a preferência simplesmente não persiste.
 */

export const ALERT_NOTIFICATIONS_STORAGE_KEY = 'bm-alert-notifications';

/** Evento disparado quando a preferência muda, para o vigia reagir na hora. */
export const ALERT_NOTIFICATIONS_EVENT = 'bm-alert-notifications-changed';

export type AlertNotificationPreference = 'on' | 'off';

/** `true` quando o navegador tem a API `Notification`. */
export function isNotificationSupported(): boolean {
  return typeof window !== 'undefined' && 'Notification' in window;
}

/** Permissão atual do site; `unsupported` quando não existe API. */
export function readPermission(): NotificationPermission | 'unsupported' {
  if (!isNotificationSupported()) {
    return 'unsupported';
  }

  return window.Notification.permission;
}

export function readNotificationPreference(): AlertNotificationPreference {
  if (typeof window === 'undefined') {
    return 'off';
  }

  try {
    return window.localStorage.getItem(ALERT_NOTIFICATIONS_STORAGE_KEY) === 'on' ? 'on' : 'off';
  } catch {
    return 'off';
  }
}

/** Grava a preferência e avisa quem estiver escutando. */
export function writeNotificationPreference(value: AlertNotificationPreference): void {
  if (typeof window === 'undefined') {
    return;
  }

  try {
    window.localStorage.setItem(ALERT_NOTIFICATIONS_STORAGE_KEY, value);
  } catch {
    // Sem storage: o aviso vale para esta aba até recarregar.
  }

  window.dispatchEvent(new Event(ALERT_NOTIFICATIONS_EVENT));
}

/**
 * `true` quando o app deve mostrar notificações agora: API existente,
 * permissão concedida e preferência ligada.
 */
export function areNotificationsActive(): boolean {
  return readPermission() === 'granted' && readNotificationPreference() === 'on';
}

/**
 * Pede permissão ao navegador — **só funciona dentro de um gesto do usuário**,
 * por isso é chamada a partir do clique no botão.
 */
export async function requestNotificationPermission(): Promise<
  NotificationPermission | 'unsupported'
> {
  if (!isNotificationSupported()) {
    return 'unsupported';
  }

  if (window.Notification.permission !== 'default') {
    return window.Notification.permission;
  }

  return window.Notification.requestPermission();
}
