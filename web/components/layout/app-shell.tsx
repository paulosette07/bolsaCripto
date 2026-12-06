import { LogOut } from 'lucide-react';
import type { ReactNode } from 'react';

import { signOutAction } from '@/app/actions/auth';
import { AlertNotifier } from '@/components/alerts/alert-notifier';
import { BrandLockup, BrandMark } from '@/components/brand/logo';
import type { FxSnapshotJson } from '@/lib/market/fx-snapshot';

import { FxBar } from './fx-bar';
import { SidebarNav } from './sidebar-nav';

interface AppShellProps {
  children: ReactNode;
  userEmail: string;
  userName: string | null;
  /** Câmbio já resolvido no servidor — a faixa do topo sai pronta no HTML. */
  fx: FxSnapshotJson | null;
}

/** Altura da faixa do dólar: a barra lateral grudada usa este offset. */
const FX_BAR_HEIGHT = '2.75rem';

export function AppShell({ children, userEmail, userName, fx }: AppShellProps) {
  const displayName = userName?.trim() || userEmail.split('@')[0] || 'Investidor';
  const initial = displayName.charAt(0).toUpperCase();

  return (
    <div className="min-h-dvh">
      {/*
        Vigia de alertas: fica no casco, não na tela de Alertas, para o aviso
        chegar também em quem está no Painel ou no Mercado. Não desenha nada.
      */}
      <AlertNotifier />

      {/* ---------- Faixa fixa do dólar (todas as telas) ---------- */}
      <FxBar fx={fx} note="Câmbio comercial · atualiza a cada 5 min" />

      <div className="lg:grid lg:grid-cols-[244px_1fr]">
        {/* ---------- Sidebar (desktop) ---------- */}
        <aside
          className="hidden border-r border-line bg-surface lg:sticky lg:flex lg:flex-col"
          style={{ top: FX_BAR_HEIGHT, height: `calc(100dvh - ${FX_BAR_HEIGHT})` }}
        >
          <div className="px-5 py-5">
            <BrandLockup />
          </div>

          <div className="flex-1 px-3">
            <SidebarNav />
          </div>

          <div className="border-t border-line p-3">
            <div className="flex items-center gap-2.5 rounded-[8px] px-2 py-2">
              <span
                aria-hidden="true"
                className="flex size-8 shrink-0 items-center justify-center rounded-full bg-surface-3 text-xs font-semibold text-ink"
              >
                {initial}
              </span>
              <div className="min-w-0 flex-1">
                <p className="truncate text-xs font-medium text-ink">{displayName}</p>
                <p className="truncate text-[11px] text-ink-faint">{userEmail}</p>
              </div>
            </div>

            <form action={signOutAction}>
              <button
                type="submit"
                className="mt-1 flex w-full items-center gap-2.5 rounded-[8px] px-3 py-2 text-xs text-ink-muted transition-colors hover:bg-surface-2 hover:text-ink"
              >
                <LogOut className="size-3.5" aria-hidden="true" strokeWidth={2} />
                Sair
              </button>
            </form>
          </div>
        </aside>

        {/* ---------- Conteúdo ---------- */}
        <div className="flex min-h-[calc(100dvh-2.75rem)] min-w-0 flex-col">
          {/* Header (mobile) */}
          <header
            className="sticky z-20 border-b border-line bg-canvas/95 backdrop-blur lg:hidden"
            style={{ top: FX_BAR_HEIGHT }}
          >
            <div className="flex items-center justify-between px-4 py-3">
              <div className="flex items-center gap-2">
                <BrandMark />
                <span className="text-sm font-semibold tracking-tight text-ink">Bolsa Monitor</span>
              </div>

              <form action={signOutAction}>
                <button
                  type="submit"
                  aria-label="Sair da conta"
                  className="flex size-8 items-center justify-center rounded-[8px] text-ink-muted transition-colors hover:bg-surface-2 hover:text-ink"
                >
                  <LogOut className="size-4" aria-hidden="true" strokeWidth={2} />
                </button>
              </form>
            </div>

            <SidebarNav />
          </header>

          <main className="min-w-0 flex-1 px-4 py-6 sm:px-6 lg:px-8 lg:py-8">
            <div className="mx-auto w-full max-w-[1180px]">{children}</div>
          </main>
        </div>
      </div>
    </div>
  );
}
