"use client";

import { Fragment, useState } from "react";
import { ChevronDown, ChevronRight } from "lucide-react";
import { useQueries, useQuery } from "@tanstack/react-query";
import { DepartmentsApi } from "@/entities/departments/api";
import type { DepartmentTreeItemResponse } from "@/entities/departments/types";
import { getApiErrorMessage } from "@/shared/api/get-api-error-message";

type DepartmentFilterTreeProps = {
  selectedDepartmentIds: string[];
  onSelectionChange: (departmentIds: string[]) => void;
};

export default function DepartmentFilterTree({
  selectedDepartmentIds,
  onSelectionChange,
}: DepartmentFilterTreeProps) {
  const [expandedIds, setExpandedIds] = useState<Set<string>>(new Set());
  const treeQuery = useQuery({
    queryKey: ["departments", "tree", false],
    queryFn: () => DepartmentsApi.getTree(false),
  });

  const expandedDepartmentIds = Array.from(expandedIds);
  const childrenQueries = useQueries({
    queries: expandedDepartmentIds.map((departmentId) => ({
      queryKey: ["departments", "children", departmentId, false],
      queryFn: () => DepartmentsApi.getChildren(departmentId, false),
    })),
  });
  const childrenQueriesById = new Map(
    expandedDepartmentIds.map((departmentId, index) => [
      departmentId,
      childrenQueries[index],
    ]),
  );
  const departments = treeQuery.data ?? [];

  const toggleExpanded = (departmentId: string) => {
    setExpandedIds((current) => {
      const next = new Set(current);
      if (next.has(departmentId)) {
        next.delete(departmentId);
      } else {
        next.add(departmentId);
      }
      return next;
    });
  };

  const toggleSelected = (departmentId: string, isSelected: boolean) => {
    onSelectionChange(
      isSelected
        ? [...selectedDepartmentIds, departmentId]
        : selectedDepartmentIds.filter((id) => id !== departmentId),
    );
  };

  const renderDepartment = (
    department: DepartmentTreeItemResponse,
    level: number,
  ): React.ReactNode => {
    const isExpanded = expandedIds.has(department.id);
    const childrenQuery = childrenQueriesById.get(department.id);
    const children = childrenQuery?.data ?? [];

    return (
      <Fragment key={department.id}>
        <li>
          <div
            className="flex items-center gap-1 border-b py-1 last:border-b-0"
            style={{ paddingLeft: `${level * 20}px` }}
          >
            <button
              type="button"
              disabled={!department.hasChildren}
              onClick={() => toggleExpanded(department.id)}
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
            <label className="flex min-w-0 flex-1 cursor-pointer items-start gap-2 rounded px-2 py-1 hover:bg-accent">
              <input
                type="checkbox"
                checked={selectedDepartmentIds.includes(department.id)}
                onChange={(event) =>
                  toggleSelected(department.id, event.target.checked)
                }
                className="mt-1 accent-primary"
              />
              <span className="min-w-0">
                <span className="block truncate text-sm">
                  {department.name}
                </span>
                <span className="block truncate text-xs text-muted-foreground">
                  {department.path}
                </span>
              </span>
            </label>
          </div>
          {isExpanded && childrenQuery?.isLoading && (
            <p
              role="status"
              className="py-2 text-sm text-muted-foreground"
              style={{ paddingLeft: `${(level + 1) * 20 + 28}px` }}
            >
              Загружаем подразделения…
            </p>
          )}
          {isExpanded && childrenQuery?.isError && (
            <p
              role="alert"
              className="py-2 text-sm text-destructive"
              style={{ paddingLeft: `${(level + 1) * 20 + 28}px` }}
            >
              {getApiErrorMessage(
                childrenQuery.error,
                "Не удалось загрузить подразделения.",
              )}
            </p>
          )}
          {isExpanded && children.length > 0 && (
            <ul>
              {children.map((child) =>
                renderDepartment(child, level + 1),
              )}
            </ul>
          )}
        </li>
      </Fragment>
    );
  };

  return (
    <details className="group relative">
      <summary className="flex h-10 cursor-pointer list-none items-center justify-between gap-3 rounded-lg border bg-background px-3 text-sm shadow-sm [&::-webkit-details-marker]:hidden">
        <span className="font-medium">Фильтр по департаментам</span>
        <span className="flex items-center gap-2 text-muted-foreground">
          {selectedDepartmentIds.length > 0 && (
            <span>
              Выбрано: {selectedDepartmentIds.length}
            </span>
          )}
          <ChevronDown
            aria-hidden="true"
            className="size-4 transition-transform group-open:rotate-180"
          />
        </span>
      </summary>
      <section
        aria-label="Фильтр по департаментам"
        className="absolute right-0 top-full z-[60] mt-2 w-[min(28rem,calc(100vw-2rem))] rounded-xl border bg-popover p-4 text-popover-foreground shadow-lg"
      >
        <div className="mb-3 flex items-center justify-between gap-3">
          <div>
            <h2 className="text-sm font-semibold">Департаменты</h2>
            <p className="text-xs text-muted-foreground">
              Офисы с любым из выбранных департаментов
            </p>
          </div>
          <button
            type="button"
            disabled={selectedDepartmentIds.length === 0}
            onClick={() => onSelectionChange([])}
            className="shrink-0 text-sm text-primary hover:underline disabled:cursor-not-allowed disabled:opacity-50"
          >
            Сбросить
          </button>
        </div>

        {treeQuery.isLoading ? (
          <p
            role="status"
            className="rounded-md border p-3 text-sm text-muted-foreground"
          >
            Загружаем иерархию департаментов…
          </p>
        ) : treeQuery.isError ? (
          <p
            role="alert"
            className="rounded-md border p-3 text-sm text-destructive"
          >
            {getApiErrorMessage(
              treeQuery.error,
              "Не удалось загрузить иерархию департаментов.",
            )}
          </p>
        ) : departments.length === 0 ? (
          <p className="rounded-md border p-3 text-sm text-muted-foreground">
            Департаменты не найдены.
          </p>
        ) : (
          <ul
            aria-label="Дерево департаментов"
            className="max-h-64 overflow-y-auto rounded-md border bg-background p-2"
          >
            {departments.map((department) => renderDepartment(department, 0))}
          </ul>
        )}
      </section>
    </details>
  );
}
