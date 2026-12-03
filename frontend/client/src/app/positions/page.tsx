"use client";

import Link from "next/link";
import { usePathname, useRouter, useSearchParams } from "next/navigation";
import { Fragment, Suspense, useEffect, useMemo, useState } from "react";
import { useQueries, useQuery } from "@tanstack/react-query";
import { BriefcaseBusiness, ChevronRight, Search, Trash2 } from "lucide-react";
import { PositionsApi } from "@/entities/positions/api";
import type { GetPositionMatrixResponse } from "@/entities/positions/types";
import CreatePositionDialog from "@/features/positions-manage/create-position-dialog";
import { Input } from "@/shared/components/ui/input";

export default function PositionsPage() {
  return (
    <Suspense
      fallback={
        <div
          role="status"
          className="mx-auto max-w-6xl py-10 text-sm text-muted-foreground"
        >
          Загружаем должности…
        </div>
      }
    >
      <PositionsPageContent />
    </Suspense>
  );
}

function PositionsPageContent() {
  const [query, setQuery] = useState("");
  const [debouncedQuery, setDebouncedQuery] = useState("");
  const [expandedIds, setExpandedIds] = useState<Set<string>>(new Set());
  const pathname = usePathname();
  const router = useRouter();
  const searchParams = useSearchParams();
  const showDeleted = searchParams.get("isDeleted") === "true";

  const updateShowDeleted = (isChecked: boolean) => {
    const params = new URLSearchParams(searchParams.toString());
    if (isChecked) {
      params.set("isDeleted", "true");
    } else {
      params.delete("isDeleted");
    }

    const queryString = params.toString();
    router.replace(queryString ? `${pathname}?${queryString}` : pathname, {
      scroll: false,
    });
    setExpandedIds(new Set());
  };

  useEffect(() => {
    const timeoutId = window.setTimeout(() => {
      setDebouncedQuery(query.trim());
    }, 500);

    return () => window.clearTimeout(timeoutId);
  }, [query]);

  const positionsQuery = useQuery({
    queryKey: ["positions", "all", showDeleted],
    queryFn: () => PositionsApi.getAllPagged(showDeleted ? true : null),
    enabled: debouncedQuery.length === 0,
  });
  const searchQuery = useQuery({
    queryKey: ["positions", "search", debouncedQuery, showDeleted],
    queryFn: () =>
      PositionsApi.searchTree(debouncedQuery, showDeleted ? true : null),
    enabled: debouncedQuery.length >= 2,
  });
  const positions = positionsQuery.data ?? [];
  const searchResults =
    debouncedQuery.length >= 2 ? (searchQuery.data ?? []) : null;
  const isLoading =
    debouncedQuery.length === 1
      ? false
      : debouncedQuery.length >= 2
        ? searchQuery.isLoading
        : positionsQuery.isLoading;
  const error =
    debouncedQuery.length >= 2
      ? searchQuery.error instanceof Error
        ? searchQuery.error.message
        : null
      : debouncedQuery.length === 0 && positionsQuery.error instanceof Error
        ? positionsQuery.error.message
        : null;

  const positionIds = new Set(positions.map((position) => position.id));
  const rootPositions = positions.filter(
    (position) => !position.parentId || !positionIds.has(position.parentId),
  );

  const expandedIdsList = useMemo(() => Array.from(expandedIds), [expandedIds]);
  const childrenQueries = useQueries({
    queries: expandedIdsList.map((positionId) => ({
      queryKey: ["positions", "children", positionId, showDeleted],
      queryFn: () => PositionsApi.getChildren(positionId),
    })),
  });
  const childrenById = useMemo(
    () =>
      expandedIdsList.reduce<Record<string, GetPositionMatrixResponse[]>>(
        (result, positionId, index) => {
          const children = childrenQueries[index]?.data;
          if (children) {
            result[positionId] = children;
          }
          return result;
        },
        {},
      ),
    [childrenQueries, expandedIdsList],
  );
  const loadingChildren = useMemo(
    () =>
      new Set(
        expandedIdsList.filter((_, index) => childrenQueries[index]?.isLoading),
      ),
    [childrenQueries, expandedIdsList],
  );
  const childrenError = childrenQueries.some((query) => query.isError)
    ? "Не удалось загрузить дочерние должности"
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

  const renderPosition = (
    position: GetPositionMatrixResponse,
    level: number,
  ): React.ReactNode => {
    const isExpanded = expandedIds.has(position.id);
    const children = childrenById[position.id] ?? [];
    const isLoadingChildren = loadingChildren.has(position.id);
    const hasChildren = position.childsIds.length > 0;

    return (
      <Fragment key={position.id}>
        <div
          className="flex items-center gap-2 border-b py-2 last:border-b-0"
          style={{ paddingLeft: `${level * 24}px` }}
        >
          <button
            type="button"
            disabled={!hasChildren}
            onClick={() => void togglePosition(position.id)}
            aria-expanded={isExpanded}
            aria-label={`${isExpanded ? "Свернуть" : "Раскрыть"} ${position.name}`}
            className="rounded p-1 text-muted-foreground hover:bg-accent disabled:invisible"
          >
            <ChevronRight
              aria-hidden="true"
              className={`size-4 transition-transform ${
                isExpanded ? "rotate-90" : ""
              }`}
            />
          </button>
          <Link href={`/positions/${position.id}`} className="min-w-0 flex-1">
            <span className="flex items-center gap-1">
              <span className="block min-w-0 truncate text-sm text-primary hover:underline">
                {position.name}
              </span>
              {showDeleted && (
                <Trash2
                  aria-hidden="true"
                  className="size-4 shrink-0 text-muted-foreground/60"
                />
              )}
            </span>
            <span className="block truncate text-xs text-muted-foreground">
              {position.path}
            </span>
          </Link>
          <span className="shrink-0 text-xs text-muted-foreground">
            {isLoadingChildren
              ? "Загрузка…"
              : hasChildren
                ? `Подчинённых: ${position.childsIds.length}`
                : ""}
          </span>
        </div>
        {isExpanded &&
          children.map((child) => renderPosition(child, level + 1))}
      </Fragment>
    );
  };

  return (
    <div className="mx-auto max-w-6xl">
      <header className="mb-8">
        <p className="text-sm font-medium text-primary">Справочник</p>
        <h1 className="mt-2 text-3xl font-semibold tracking-tight sm:text-4xl">
          Должности
        </h1>
        <p className="mt-3 max-w-2xl text-sm leading-6 text-muted-foreground sm:text-base">
          Иерархия должностей организации. Раскройте строку, чтобы увидеть
          подчинённые должности.
        </p>
      </header>

      <div className="mb-5 flex flex-col gap-3 sm:flex-row sm:items-start">
        <div className="flex w-full flex-col gap-2 sm:max-w-sm">
          <div className="relative w-full">
            <Search
              aria-hidden="true"
              className="absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground"
            />
            <Input
              value={query}
              onChange={(event) => setQuery(event.target.value)}
              placeholder="Поиск по названию"
              className="pl-9"
            />
          </div>
          <label className="flex cursor-pointer items-center gap-2 text-sm text-muted-foreground">
            <input
              type="checkbox"
              checked={showDeleted}
              onChange={(event) => updateShowDeleted(event.target.checked)}
              className="accent-primary"
            />
            Показать удалённые
          </label>
        </div>
        <CreatePositionDialog />
      </div>

      {(error || childrenError) && (
        <p
          role="alert"
          className="mb-4 rounded-lg border border-destructive/30 bg-destructive/5 px-4 py-3 text-sm text-destructive"
        >
          {error ?? childrenError}
        </p>
      )}

      <section
        aria-label="Иерархия должностей"
        className="overflow-hidden rounded-xl border bg-card"
      >
        <div className="flex items-center justify-between border-b px-5 py-4">
          <h2 className="font-semibold">
            {debouncedQuery ? "Результаты поиска" : "Иерархия"}
          </h2>
          <span className="text-sm text-muted-foreground">
            {debouncedQuery
              ? debouncedQuery.length === 1
                ? "Минимум 2 символа"
                : isLoading
                  ? "Поиск…"
                  : `${searchResults?.length ?? 0} найдено`
              : `${rootPositions.length} корневых`}
          </span>
        </div>

        {isLoading ? (
          <div className="space-y-3 p-5">
            {Array.from({ length: 5 }).map((_, index) => (
              <div
                key={index}
                className="h-12 animate-pulse rounded-lg bg-muted/50"
              />
            ))}
          </div>
        ) : debouncedQuery.length === 1 ? (
          <p className="px-5 py-12 text-center text-sm text-muted-foreground">
            Введите не менее двух символов для поиска.
          </p>
        ) : searchResults !== null ? (
          searchResults.length > 0 ? (
            <div>
              {searchResults.map((position) => (
                <div
                  key={position.id}
                  className="flex items-center gap-2 border-b py-2 last:border-b-0"
                >
                  <span className="size-6 shrink-0" />
                  <div className="min-w-0 flex-1">
                    <Link
                      href={`/positions/${position.id}`}
                      className="flex items-center gap-1 truncate text-sm text-primary hover:underline"
                    >
                      <span className="truncate">{position.name}</span>
                      {showDeleted && (
                        <Trash2
                          aria-hidden="true"
                          className="size-4 shrink-0 text-muted-foreground/60"
                        />
                      )}
                    </Link>
                    <p className="truncate text-xs text-muted-foreground">
                      {position.ancestors
                        .map((ancestor) => ancestor.name)
                        .concat(position.name)
                        .join(" / ")}
                    </p>
                  </div>
                  {position.hasChildren && (
                    <span className="shrink-0 text-xs text-muted-foreground">
                      Подчинённых: {position.childrenCount}
                    </span>
                  )}
                </div>
              ))}
            </div>
          ) : (
            <p className="px-5 py-12 text-center text-sm text-muted-foreground">
              Должности не найдены.
            </p>
          )
        ) : rootPositions.length > 0 ? (
          <div>
            {rootPositions.map((position) => renderPosition(position, 0))}
          </div>
        ) : (
          <div className="flex min-h-56 flex-col items-center justify-center px-5 text-center">
            <BriefcaseBusiness
              aria-hidden="true"
              className="mb-3 size-8 text-muted-foreground"
            />
            <p className="font-medium">Должности не найдены</p>
            {!error && (
              <p className="mt-1 text-sm text-muted-foreground">
                В справочнике пока нет должностей.
              </p>
            )}
          </div>
        )}
      </section>
    </div>
  );
}
