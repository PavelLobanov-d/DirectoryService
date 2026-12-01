"use client";

import { Fragment, useState } from "react";
import { ChevronRight } from "lucide-react";
import { useQueries, useQuery } from "@tanstack/react-query";
import { DepartmentsApi } from "@/entities/departments/api";
import type { DepartmentTreeItemResponse } from "@/entities/departments/types";
import { getApiErrorMessage } from "@/shared/api/get-api-error-message";

type DepartmentSelection = {
  id: string;
  label: string;
};

type DepartmentHierarchyPickerProps = {
  onSelect: (department: DepartmentSelection) => void;
  excludedDepartmentIds?: readonly string[];
  excludedPath?: string;
};

export default function DepartmentHierarchyPicker({
  onSelect,
  excludedDepartmentIds = [],
  excludedPath,
}: DepartmentHierarchyPickerProps) {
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
  const childrenById = new Map(
    expandedDepartmentIds.map((departmentId, index) => [
      departmentId,
      childrenQueries[index]?.data ?? [],
    ]),
  );
  const queryIndexById = new Map(
    expandedDepartmentIds.map((departmentId, index) => [
      departmentId,
      index,
    ]),
  );
  const departments = treeQuery.data ?? [];

  const toggleDepartment = (departmentId: string) => {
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

  const renderDepartment = (
    department: DepartmentTreeItemResponse,
    level: number,
    ancestorNames: string[],
  ): React.ReactNode => {
    const isExpanded = expandedIds.has(department.id);
    const children = childrenById.get(department.id) ?? [];
    const queryIndex = queryIndexById.get(department.id);
    const childrenQuery =
      queryIndex === undefined ? undefined : childrenQueries[queryIndex];
    const label = [...ancestorNames, department.name].join(" / ");
    const isExcluded =
      excludedDepartmentIds.includes(department.id) ||
      Boolean(
        excludedPath &&
          (department.path === excludedPath ||
            department.path.startsWith(`${excludedPath}.`)),
      );

    return (
      <Fragment key={department.id}>
        <div
          className="flex items-center gap-1 border-b py-1 last:border-b-0"
          style={{ paddingLeft: `${level * 20}px` }}
        >
          <button
            type="button"
            disabled={!department.hasChildren}
            onClick={() => toggleDepartment(department.id)}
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
          <button
            type="button"
            disabled={isExcluded}
            onClick={() => onSelect({ id: department.id, label })}
            className="min-w-0 flex-1 rounded px-2 py-1 text-left hover:bg-accent disabled:cursor-not-allowed disabled:opacity-50"
          >
            <span className="block truncate text-sm">{department.name}</span>
            <span className="block truncate text-xs text-muted-foreground">
              {department.path}
            </span>
          </button>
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
        {isExpanded &&
          children.map((child) =>
            renderDepartment(child, level + 1, [...ancestorNames, department.name]),
          )}
      </Fragment>
    );
  };

  if (treeQuery.isLoading) {
    return (
      <p role="status" className="rounded-md border p-3 text-sm text-muted-foreground">
        Загружаем иерархию департаментов…
      </p>
    );
  }

  if (treeQuery.isError) {
    return (
      <p role="alert" className="rounded-md border p-3 text-sm text-destructive">
        {getApiErrorMessage(
          treeQuery.error,
          "Не удалось загрузить иерархию департаментов.",
        )}
      </p>
    );
  }

  if (departments.length === 0) {
    return (
      <p className="rounded-md border p-3 text-sm text-muted-foreground">
        Департаменты не найдены.
      </p>
    );
  }

  return (
    <div
      aria-label="Иерархия департаментов"
      className="max-h-64 overflow-y-auto rounded-md border bg-background p-2"
    >
      {departments.map((department) =>
        renderDepartment(department, 0, []),
      )}
    </div>
  );
}
