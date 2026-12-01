"use client";

import Link from "next/link";
import { useState } from "react";
import { Dialog } from "@base-ui/react/dialog";
import { History, X } from "lucide-react";
import { useQuery } from "@tanstack/react-query";
import { StatisticsApi } from "@/entities/statistics/api";
import type { StatisticEvent } from "@/entities/statistics/types";
import { getApiErrorMessage } from "@/shared/api/get-api-error-message";
import { Button } from "@/shared/components/ui/button";

type StatisticsEntityType = "department" | "office" | "position";

type EntityStatisticsDialogProps = {
  entityId: string;
  entityName: string;
  entityType: StatisticsEntityType;
};

const entityTypeLabels: Record<StatisticsEntityType, string> = {
  department: "департамента",
  office: "офиса",
  position: "должности",
};

const entityPaths: Record<string, string> = {
  Department: "departments",
  Location: "locations",
  PositionMatrix: "positions",
};

function formatDateTime(value: string) {
  return new Intl.DateTimeFormat("ru-RU", {
    dateStyle: "medium",
    timeStyle: "short",
  }).format(new Date(value));
}

function getEntityHref(typeName: string | null, id: string | null) {
  if (!typeName || !id) {
    return null;
  }

  const path = entityPaths[typeName];
  return path ? `/${path}/${id}` : null;
}

function StatisticEventItem({ event }: { event: StatisticEvent }) {
  const target = getEntityHref(event.parentTypeName, event.parentId);

  return (
    <li className="rounded-lg border p-4">
      <p className="font-medium">{event.description}</p>
      <div className="mt-2 flex flex-wrap items-center justify-between gap-x-4 gap-y-1 text-xs text-muted-foreground">
        <span>
          {event.objectTypeName} · {event.userName}
        </span>
        <time dateTime={event.dateTime}>{formatDateTime(event.dateTime)}</time>
      </div>
      {target && (
        <Link
          href={target}
          className="mt-3 inline-block text-sm text-primary hover:underline"
        >
          Открыть связанный объект
        </Link>
      )}
    </li>
  );
}

export default function EntityStatisticsDialog({
  entityId,
  entityName,
  entityType,
}: EntityStatisticsDialogProps) {
  const [open, setOpen] = useState(false);

  const statisticsQuery = useQuery({
    queryKey: ["statistics", entityType, entityId],
    queryFn: () => StatisticsApi.getByObjectId(entityId),
    enabled: open,
  });

  const events = statisticsQuery.data ?? [];

  return (
    <Dialog.Root open={open} onOpenChange={setOpen}>
      <Button
        type="button"
        variant="outline"
        onClick={() => setOpen(true)}
      >
        <History aria-hidden="true" />
        Статистика
      </Button>
      <Dialog.Portal>
        <Dialog.Backdrop className="fixed inset-0 z-50 bg-black/50 transition-opacity data-ending-style:opacity-0 data-starting-style:opacity-0" />
        <Dialog.Popup className="fixed left-1/2 top-1/2 z-50 flex max-h-[calc(100vh-2rem)] w-[calc(100%-2rem)] max-w-2xl -translate-x-1/2 -translate-y-1/2 flex-col overflow-hidden rounded-xl border bg-background p-6 text-foreground shadow-lg outline-none">
          <div className="flex items-start justify-between gap-4">
            <div>
              <Dialog.Title className="text-lg font-semibold">
                Статистика {entityTypeLabels[entityType]}
              </Dialog.Title>
              <Dialog.Description className="mt-1 text-sm text-muted-foreground">
                События для «{entityName}».
              </Dialog.Description>
            </div>
            <Dialog.Close
              aria-label="Закрыть"
              className="rounded-md p-1 text-muted-foreground hover:bg-muted"
            >
              <X aria-hidden="true" className="size-4" />
            </Dialog.Close>
          </div>

          <div className="mt-4 min-h-0 flex-1 overflow-y-auto">
            {statisticsQuery.isLoading ? (
              <p role="status" className="py-8 text-center text-sm text-muted-foreground">
                Загружаем события…
              </p>
            ) : statisticsQuery.isError ? (
              <p role="alert" className="py-8 text-center text-sm text-destructive">
                {getApiErrorMessage(
                  statisticsQuery.error,
                  "Не удалось загрузить статистику.",
                )}
              </p>
            ) : events.length > 0 ? (
              <ul className="space-y-2">
                {events.map((event) => (
                  <StatisticEventItem
                    key={event.id}
                    event={event}
                  />
                ))}
              </ul>
            ) : (
              <p className="py-8 text-center text-sm text-muted-foreground">
                События не найдены.
              </p>
            )}
          </div>
        </Dialog.Popup>
      </Dialog.Portal>
    </Dialog.Root>
  );
}
