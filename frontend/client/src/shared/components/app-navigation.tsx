"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import {
  BriefcaseBusiness,
  Building2,
  LayoutDashboard,
  Menu,
  Network,
  X,
} from "lucide-react";
import { useState } from "react";
import { Button } from "@/shared/components/ui/button";

const navigation = [
  { title: "Обзор", href: "/", icon: LayoutDashboard },
  { title: "Офисы", href: "/locations", icon: Building2 },
  { title: "Должности", href: "/positions", icon: BriefcaseBusiness },
  { title: "Департаменты", href: "/departments", icon: Network },
];

function NavigationLinks({ onNavigate }: { onNavigate?: () => void }) {
  const pathname = usePathname();

  return (
    <nav aria-label="Основная навигация" className="space-y-1">
      {navigation.map(({ title, href, icon: Icon }) => {
        const isActive =
          href === "/"
            ? pathname === "/"
            : pathname === href || pathname.startsWith(`${href}/`);

        return (
          <Link
            key={href}
            href={href}
            aria-current={isActive ? "page" : undefined}
            onClick={onNavigate}
            className={`flex items-center gap-3 rounded-lg px-3 py-2 text-sm font-medium transition-colors focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring ${
              isActive
                ? "bg-primary text-primary-foreground shadow-sm"
                : "text-muted-foreground hover:bg-accent hover:text-accent-foreground"
            }`}
          >
            <Icon aria-hidden="true" className="size-4 shrink-0" />
            {title}
          </Link>
        );
      })}
    </nav>
  );
}

function SidebarContent({ onNavigate }: { onNavigate?: () => void }) {
  return (
    <>
      <Link
        href="/"
        onClick={onNavigate}
        className="flex h-16 items-center gap-3 border-b px-5 focus-visible:outline-2 focus-visible:outline-offset-[-2px] focus-visible:outline-ring"
      >
        <span className="flex size-9 items-center justify-center rounded-xl bg-sidebar-primary text-sidebar-primary-foreground">
          <Building2 aria-hidden="true" className="size-5" />
        </span>
        <span className="min-w-0">
          <span className="block truncate text-sm font-semibold tracking-tight">
            Directory Service
          </span>
          <span className="block text-xs text-muted-foreground">
            Рабочее пространство
          </span>
        </span>
      </Link>

      <div className="flex-1 px-3 py-6">
        <p className="mb-3 px-3 text-xs font-medium text-muted-foreground">
          Навигация
        </p>
        <NavigationLinks onNavigate={onNavigate} />
      </div>

      <div className="border-t p-4">
        <div className="rounded-lg bg-sidebar-accent/60 px-3 py-3">
          <p className="text-xs font-medium">Справочная система</p>
          <p className="mt-1 text-xs leading-5 text-muted-foreground">
            Единое пространство данных организации
          </p>
        </div>
      </div>
    </>
  );
}

export function AppNavigation() {
  return (
    <aside className="hidden w-64 shrink-0 flex-col border-r bg-sidebar text-sidebar-foreground md:flex">
      <SidebarContent />
    </aside>
  );
}

export function MobileSidebarToggle() {
  const [isOpen, setIsOpen] = useState(false);

  return (
    <>
      <Button
        type="button"
        variant="ghost"
        size="icon"
        className="md:hidden"
        aria-label={isOpen ? "Закрыть меню" : "Открыть меню"}
        aria-expanded={isOpen}
        aria-controls="mobile-sidebar"
        onClick={() => setIsOpen((open) => !open)}
      >
        {isOpen ? <X aria-hidden="true" /> : <Menu aria-hidden="true" />}
      </Button>

      {isOpen && (
        <div className="fixed inset-x-0 bottom-0 top-16 z-40 md:hidden">
          <button
            type="button"
            aria-label="Закрыть меню"
            className="absolute inset-0 size-full bg-black/40"
            onClick={() => setIsOpen(false)}
          />
          <aside
            id="mobile-sidebar"
            aria-label="Мобильная навигация"
            className="absolute inset-y-0 left-0 flex w-72 max-w-[calc(100vw-3rem)] flex-col border-r bg-sidebar text-sidebar-foreground shadow-xl"
          >
            <SidebarContent onNavigate={() => setIsOpen(false)} />
          </aside>
        </div>
      )}
    </>
  );
}
