"use client";

import Link from "next/link";
import { usePathname, useRouter, useSearchParams } from "next/navigation";
import { Fragment, Suspense, useEffect, useMemo, useState } from "react";
import {
  Building2,
  ChevronRight,
  Network,
  Search,
  Trash2,
} from "lucide-react";
import { DepartmentsApi } from "@/entities/departments/api";
import type { DepartmentTreeItemResponse } from "@/entities/departments/types";
import { Input } from "@/shared/components/ui/input";
import { useQueries, useQuery } from "@tanstack/react-query";
import CreateDepartmentDialog from "@/features/departments-manage/create-department-dialog";

export default function DepartmentsPage() {
  return (
    <Suspense
      fallback={
        <div
          role="status"
          className="mx-auto max-w-6xl py-10 text-sm text-muted-foreground"
        >
          Загружаем департаменты…
        </div>
      }
    >
      <DepartmentsPageContent />
    </Suspense>
  );
}

function DepartmentsPageContent() {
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

  const treeQuery = useQuery({
    queryKey: ["departments", "tree", showDeleted],
    queryFn: () => DepartmentsApi.getTree(showDeleted),
    enabled: debouncedQuery.length === 0,
  });

  const searchQuery = useQuery({
    queryKey: ["departments", "search", debouncedQuery, showDeleted],
    queryFn: () => DepartmentsApi.searchTree(debouncedQuery, showDeleted),
    enabled: debouncedQuery.length >= 2,
  });

  const expandedDepartmentIds = useMemo(
    () => Array.from(expandedIds),
    [expandedIds],
  );

  const childrenQueries = useQueries({
    queries: expandedDepartmentIds.map((departmentId) => ({
      queryKey: ["departments", "children", departmentId, showDeleted],
      queryFn: () => DepartmentsApi.getChildren(departmentId, showDeleted),
    })),
  });

  const childrenById = useMemo(
    () =>
      expandedDepartmentIds.reduce<
        Record<string, DepartmentTreeItemResponse[]>
      >((result, departmentId, index) => {
        const children = childrenQueries[index]?.data;
        if (children) {
          result[departmentId] = children;
        }
        return result;
      }, {}),
    [childrenQueries, expandedDepartmentIds],
  );

  const loadingChildren = useMemo(
    () =>
      new Set(
        expandedDepartmentIds.filter(
          (_, index) => childrenQueries[index]?.isLoading,
        ),
      ),
    [childrenQueries, expandedDepartmentIds],
  );

  const departments = treeQuery.data ?? [];
  const searchResults =
    debouncedQuery.length >= 2 ? (searchQuery.data ?? null) : null;
  const isLoading =
    debouncedQuery.length === 1
      ? false
      : debouncedQuery.length >= 2
        ? searchQuery.isLoading
        : treeQuery.isLoading;

  const error =
    debouncedQuery.length === 1
      ? "Введите не менее двух символов для поиска."
      : debouncedQuery.length >= 2
        ? searchQuery.error instanceof Error
          ? searchQuery.error.message
          : null
        : treeQuery.error instanceof Error
          ? treeQuery.error.message
          : null;

  const toggleDepartment = (departmentId: string) => {
    if (expandedIds.has(departmentId)) {
      setExpandedIds((current) => {
        const next = new Set(current);
        next.delete(departmentId);
        return next;
      });
      return;
    }

    setExpandedIds((current) => new Set(current).add(departmentId));
  };

  const renderTreeItem = (
    department: DepartmentTreeItemResponse,
    level: number,
  ): React.ReactNode => {
    const isExpanded = expandedIds.has(department.id);
    const children = childrenById[department.id] ?? [];
    const isLoadingChildren = loadingChildren.has(department.id);

    return (
      <Fragment key={department.id}>
        <div
          className="flex items-center gap-2 border-b py-2 last:border-b-0"
          style={{ paddingLeft: `${level * 24}px` }}
        >
          <button
            type="button"
            disabled={!department.hasChildren}
            onClick={() => void toggleDepartment(department.id)}
            aria-expanded={isExpanded}
            aria-label={`${isExpanded ? "Свернуть" : "Раскрыть"} ${department.name}`}
            className="rounded p-1 text-muted-foreground hover:bg-accent disabled:invisible"
          >
            <ChevronRight
              aria-hidden="true"
              className={`size-4 transition-transform ${
                isExpanded ? "rotate-90" : ""
              }`}
            />
          </button>
          <Link
            href={`/departments/${department.id}`}
            className="min-w-0 flex-1"
          >
            <span className="flex items-center gap-1">
              <span className="block min-w-0 truncate text-sm text-primary hover:underline">
                {department.name}
              </span>
              {department.deletedAt && (
                <>
                  <Trash2
                    aria-hidden="true"
                    className="size-4 shrink-0 text-muted-foreground/60"
                  />
                  <span className="sr-only">Удалённый департамент</span>
                </>
              )}
            </span>
            <span className="block truncate text-xs text-muted-foreground">
              {department.path}
            </span>
          </Link>
          <span className="shrink-0 text-xs text-muted-foreground">
            {isLoadingChildren
              ? "Загрузка…"
              : department.hasChildren
                ? `Подразделений: ${department.childrenCount}`
                : ""}
          </span>
        </div>
        {isExpanded &&
          children.map((child) => renderTreeItem(child, level + 1))}
      </Fragment>
    );
  };

  return (
    <div className="mx-auto max-w-6xl">
      <header className="mb-8">
        <p className="text-sm font-medium text-primary">Справочник</p>
        <h1 className="mt-2 text-3xl font-semibold tracking-tight sm:text-4xl">
          Департаменты
        </h1>
        <p className="mt-3 max-w-2xl text-sm leading-6 text-muted-foreground sm:text-base">
          Структура и подразделения организации. Раскройте строку, чтобы увидеть
          дочерние департаменты.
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
        <CreateDepartmentDialog />
      </div>

      {error && (
        <p
          role="alert"
          className="mb-4 rounded-lg border border-destructive/30 bg-destructive/5 px-4 py-3 text-sm text-destructive"
        >
          {error}
        </p>
      )}

      <section
        aria-label="Дерево департаментов"
        className="overflow-hidden rounded-xl border bg-card"
      >
        <div className="flex items-center justify-between border-b px-5 py-4">
          <div className="flex items-center gap-2">
            <Network
              aria-hidden="true"
              className="size-4 text-muted-foreground"
            />
            <h2 className="font-semibold">
              {searchResults ? "Результаты поиска" : "Структура"}
            </h2>
          </div>
          <span className="text-sm text-muted-foreground">
            {searchResults
              ? `${searchResults.length} найдено`
              : `${departments.length} корневых`}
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
        ) : searchResults ? (
          searchResults.length > 0 ? (
            <div>
              {searchResults.map((department) => (
                <div
                  key={department.id}
                  className="flex items-center gap-2 border-b py-2 last:border-b-0"
                >
                  <span className="size-6 shrink-0" />
                  <div className="min-w-0 flex-1">
                    <Link
                      href={`/departments/${department.id}`}
                      className="flex min-w-0 items-center gap-1 truncate text-sm text-primary hover:underline"
                    >
                      <span className="truncate">{department.name}</span>
                      {department.deletedAt && (
                        <>
                          <Trash2
                            aria-hidden="true"
                            className="size-4 shrink-0 text-muted-foreground/60"
                          />
                          <span className="sr-only">
                            Удалённый департамент
                          </span>
                        </>
                      )}
                    </Link>
                    <p className="truncate text-xs text-muted-foreground">
                      {department.ancestors
                        .map((ancestor) => ancestor.name)
                        .join(" / ")}
                      {department.ancestors.length > 0 ? " / " : ""}
                      {department.name}
                    </p>
                  </div>
                  {department.hasChildren && (
                    <span className="shrink-0 text-xs text-muted-foreground">
                      Подразделений: {department.childrenCount}
                    </span>
                  )}
                </div>
              ))}
            </div>
          ) : (
            <p className="px-5 py-12 text-center text-sm text-muted-foreground">
              Департаменты не найдены.
            </p>
          )
        ) : departments.length > 0 ? (
          <div>{departments.map((item) => renderTreeItem(item, 0))}</div>
        ) : (
          <div className="flex min-h-56 flex-col items-center justify-center px-5 text-center">
            <Building2
              aria-hidden="true"
              className="mb-3 size-8 text-muted-foreground"
            />
            <p className="font-medium">Департаменты не найдены</p>
            {!error && (
              <p className="mt-1 text-sm text-muted-foreground">
                В справочнике пока нет корневых подразделений.
              </p>
            )}
          </div>
        )}
      </section>
    </div>
  );
}
