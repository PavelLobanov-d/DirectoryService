import type { ReactNode } from "react";
import { AppNavigation, MobileSidebarToggle } from "./app-navigation";

export default function AppShell({ children }: { children: ReactNode }) {
  return (
    <div className="flex min-h-screen bg-background">
      <AppNavigation />
      <div className="flex min-w-0 flex-1 flex-col">
        <header className="relative z-50 flex h-16 items-center justify-between border-b bg-background px-5 md:px-8">
          <div className="flex items-center gap-3">
            <MobileSidebarToggle />
            <div>
              <p className="text-sm font-medium">Directory Service</p>
              <p className="text-xs text-muted-foreground">
                Справочная информация организации
              </p>
            </div>
          </div>
          <span className="rounded-full border bg-muted/50 px-3 py-1 text-xs font-medium text-muted-foreground">
            Внутренний портал
          </span>
        </header>
        <main className="flex-1 p-5 sm:p-7 lg:p-10">{children}</main>
      </div>
    </div>
  );
}
