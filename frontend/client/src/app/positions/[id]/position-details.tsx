"use client";

import Link from "next/link";
import { Fragment, use, useMemo, useState } from "react";
import { useQueries, useQuery } from "@tanstack/react-query";
import {
  ArrowLeft,
  BriefcaseBusiness,
  ChevronRight,
  Network,
} from "lucide-react";
import { PositionsApi } from "@/entities/positions/api";
import type { GetPositionMatrixResponse } from "@/entities/positions/types";
import { Button } from "@/shared/components/ui/button";
import {
  Card,
  CardContent,
  CardDescription,
  CardHeader,
  CardTitle,
} from "@/shared/components/ui/card";

export default function PositionDetails({
  params,
}: {
  params: Promise<{ id: string }>;
}) {
  const { id } = use(params);
  const [expandedIds, setExpandedIds] = useState<Set<string>>(new Set());

  const positionQuery = useQuery({
    queryKey: ["positions", "details", id],
    queryFn: () => PositionsApi.getById(id),
  });
  const position = positionQuery.data;

  const parentQuery = useQuery({
    queryKey: ["positions", "details", position?.parentId],
    queryFn: () => PositionsApi.getById(position!.parentId as string),
    enabled: Boolean(position?.parentId),
  });
  const parent = parentQuery.data ?? null;

  const childrenQuery = useQuery({
    queryKey: ["positions", "children", id],
    queryFn: () => PositionsApi.getChildren(id),
  });
  const children = childrenQuery.data ?? [];
  const isLoading =
    positionQuery.isLoading ||
    childrenQuery.isLoading ||
    (Boolean(position?.parentId) && parentQuery.isLoading);
  const error =
    positionQuery.error instanceof Error
      ? positionQuery.error.message
      : childrenQuery.error instanceof Error
        ? childrenQuery.error.message
        : parentQuery.error instanceof Error
          ? parentQuery.error.message
          : null;

  const expandedIdsList = useMemo(() => Array.from(expandedIds), [expandedIds]);
  const childQueries = useQueries({
    queries: expandedIdsList.map((positionId) => ({
      queryKey: ["positions", "children", positionId],
      queryFn: () => PositionsApi.getChildren(positionId),
    })),
  });
  const childrenById = useMemo(
    () =>
      expandedIdsList.reduce<Record<string, GetPositionMatrixResponse[]>>(
        (result, positionId, index) => {
          const data = childQueries[index]?.data;
          if (data) {
            result[positionId] = data;
          }
          return result;
        },
        {},
      ),
    [childQueries, expandedIdsList],
  );
  const loadingIds = useMemo(
    () =>
      new Set(
        expandedIdsList.filter((_, index) => childQueries[index]?.isLoading),
      ),
    [childQueries, expandedIdsList],
  );
  const childrenError = childQueries.some((query) => query.isError)
    ? "Не удалось загрузить подчинённые должности"
    : null;

  const togglePosition = (positionId: string) => {
    if (expandedIds.has(positionId)) {
      setExpandedIds((current) => {
        const next = new Set(current);
        next.delete(positionId);
        return next;
      });
      return;
    }

    setExpandedIds((current) => new Set(current).add(positionId));
  };

  const renderPositionTree = (
    item: GetPositionMatrixResponse,
    level: number,
  ): React.ReactNode => {
    const expanded = expandedIds.has(item.id);
    const loading = loadingIds.has(item.id);
    const hasChildren = item.childsIds.length > 0;

    return (
      <Fragment key={item.id}>
        <div
          className="flex items-center gap-2 border-b py-2 last:border-b-0"
          style={{ paddingLeft: `${level * 24}px` }}
        >
          <button
            type="button"
            disabled={!hasChildren}
            aria-expanded={expanded}
            aria-label={`${expanded ? "Свернуть" : "Раскрыть"} ${item.name}`}
            onClick={() => void togglePosition(item.id)}
            className="rounded p-1 text-muted-foreground hover:bg-accent disabled:invisible"
          >
            <ChevronRight
              aria-hidden="true"
              className={`size-4 transition-transform ${
                expanded ? "rotate-90" : ""
              }`}
            />
          </button>
          <Link
            href={`/positions/${item.id}`}
            className="min-w-0 flex-1 text-sm text-primary hover:underline"
          >
            {item.name}
          </Link>
          <span className="shrink-0 text-xs text-muted-foreground">
            {loading
              ? "Загрузка…"
              : hasChildren
                ? `Подчинённых: ${item.childsIds.length}`
                : ""}
          </span>
        </div>
        {expanded &&
          (childrenById[item.id] ?? []).map((child) =>
            renderPositionTree(child, level + 1),
          )}
      </Fragment>
    );
  };

  return (
    <div className="mx-auto max-w-4xl">
      <Link href="/positions" className="mb-6 inline-flex">
        <Button variant="ghost" size="sm">
          <ArrowLeft aria-hidden="true" />
          К списку должностей
        </Button>
      </Link>

      {error ? (
        <div
          role="alert"
          className="rounded-xl border border-destructive/30 bg-destructive/5 px-6 py-10 text-center"
        >
          <p className="font-medium text-destructive">{error}</p>
          <p className="mt-2 text-sm text-muted-foreground">
            Проверьте идентификатор должности и доступность backend.
          </p>
        </div>
      ) : isLoading ? (
        <div className="h-72 animate-pulse rounded-xl border bg-muted/40" />
      ) : position ? (
        <>
          <header className="mb-8">
            <p className="text-sm font-medium text-primary">Должность</p>
            <h1 className="mt-2 text-3xl font-semibold tracking-tight sm:text-4xl">
              {position.name}
            </h1>
            <p className="mt-3 text-sm text-muted-foreground">
              Путь в иерархии: {position.path}
            </p>
          </header>

          <Card>
            <CardHeader>
              <span className="mb-3 flex size-12 items-center justify-center rounded-xl bg-primary/10 text-primary">
                <BriefcaseBusiness aria-hidden="true" className="size-6" />
              </span>
              <CardTitle>Информация о должности</CardTitle>
              <CardDescription>Идентификатор: {position.id}</CardDescription>
            </CardHeader>
            <CardContent className="space-y-6">
              <div>
                <p className="text-sm font-medium text-muted-foreground">
                  Родительская должность
                </p>
                {position.parentId ? (
                  <Link
                    href={`/positions/${position.parentId}`}
                    className="mt-1 inline-block text-sm text-primary hover:underline"
                  >
                    {parent?.name ?? position.parentId}
                  </Link>
                ) : (
                  <p className="mt-1 text-sm">Корневая должность</p>
                )}
              </div>

              <div>
                <div className="mb-3 flex items-center gap-2">
                  <Network
                    aria-hidden="true"
                    className="size-4 text-muted-foreground"
                  />
                  <p className="text-sm font-medium text-muted-foreground">
                    Подчинённые должности
                  </p>
                </div>
                {children.length > 0 ? (
                  <div>
                    <div className="divide-y">
                      {children.map((child) =>
                        renderPositionTree(child, 0),
                      )}
                    </div>
                    {childrenError && (
                      <p role="alert" className="mt-2 text-sm text-destructive">
                        {childrenError}
                      </p>
                    )}
                  </div>
                ) : (
                  <p className="text-sm text-muted-foreground">
                    Подчинённых должностей нет.
                  </p>
                )}
              </div>
            </CardContent>
          </Card>
        </>
      ) : null}
    </div>
  );
}
