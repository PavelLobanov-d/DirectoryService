"use client";

import Link from "next/link";
import { use, useMemo, useState } from "react";
import { useQueries, useQuery } from "@tanstack/react-query";
import {
  ArrowLeft,
  Building2,
  ChevronDown,
  ChevronRight,
  Network,
} from "lucide-react";
import { DepartmentsApi } from "@/entities/departments/api";
import type { GetDepartmentResponse } from "@/entities/departments/types";
import { LocationsApi } from "@/entities/locations/api";
import DeleteLocationDialog from "@/features/locations-manage/delete-location-dialog";
import EditLocationDialog from "@/features/locations-manage/edit-location-dialog";
import RestoreLocationDialog from "@/features/locations-manage/restore-location-dialog";
import EntityStatisticsDialog from "@/features/statistics/entity-statistics-dialog";
import { Button } from "@/shared/components/ui/button";
import {
  Card,
  CardContent,
  CardDescription,
  CardHeader,
  CardTitle,
} from "@/shared/components/ui/card";

export default function LocationDetails({
  params,
  isDeleted,
}: {
  params: Promise<{ id: string }>;
  isDeleted: boolean;
}) {
  const { id } = use(params);
  const [isDepartmentsExpanded, setIsDepartmentsExpanded] = useState(false);
  const [expandedDepartmentIds, setExpandedDepartmentIds] = useState<
    Set<string>
  >(new Set());

  const locationQuery = useQuery({
    queryKey: ["locations", "details", id, isDeleted],
    queryFn: () => LocationsApi.getLocationById(id, isDeleted),
  });
  const location = locationQuery.data;
  const isLoading = locationQuery.isLoading;
  const error =
    locationQuery.error instanceof Error
      ? locationQuery.error.message
      : null;

  const departmentIds = useMemo(
    () => (isDepartmentsExpanded ? (location?.departmentIds ?? []) : []),
    [isDepartmentsExpanded, location?.departmentIds],
  );
  const departmentQueries = useQueries({
    queries: departmentIds.map((departmentId) => ({
      queryKey: ["departments", "details", departmentId],
      queryFn: () => DepartmentsApi.getById(departmentId),
    })),
  });
  const departments = departmentQueries.flatMap((query) =>
    query.data ? [query.data] : [],
  );
  const departmentsByParentId = useMemo(() => {
    const departmentIds = new Set(departments.map((department) => department.id));

    return departments.reduce<Record<string, GetDepartmentResponse[]>>(
      (result, department) => {
        const parentId =
          department.parentId && departmentIds.has(department.parentId)
            ? department.parentId
            : "";
        const siblings = result[parentId] ?? [];
        siblings.push(department);
        result[parentId] = siblings;
        return result;
      },
      {},
    );
  }, [departments]);
  const isDepartmentsLoading = departmentQueries.some(
    (query) => query.isLoading,
  );
  const departmentsError = departmentQueries.some((query) => query.isError)
    ? "Не удалось загрузить названия некоторых департаментов."
    : null;

  const toggleDepartments = () => {
    if (!location?.departmentIds.length) {
      return;
    }
    setIsDepartmentsExpanded((current) => !current);
  };

  const toggleDepartment = (departmentId: string) => {
    setExpandedDepartmentIds((current) => {
      const next = new Set(current);
      if (next.has(departmentId)) {
        next.delete(departmentId);
      } else {
        next.add(departmentId);
      }
      return next;
    });
  };

  const renderDepartmentTree = (
    department: GetDepartmentResponse,
    level: number,
  ): React.ReactNode => {
    const children = departmentsByParentId[department.id] ?? [];
    const isExpanded = expandedDepartmentIds.has(department.id);

    return (
      <li key={department.id}>
        <div
          className="flex items-center gap-2 border-b py-2 last:border-b-0"
          style={{ paddingLeft: `${level * 24}px` }}
        >
          <button
            type="button"
            disabled={children.length === 0}
            aria-expanded={children.length > 0 ? isExpanded : undefined}
            aria-label={`${isExpanded ? "Свернуть" : "Раскрыть"} ${department.name}`}
            onClick={() => toggleDepartment(department.id)}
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
            aria-label={`Открыть департамент ${department.name}`}
            className="min-w-0 flex-1"
          >
            <span className="block truncate text-sm text-primary hover:underline">
              {department.name}
            </span>
            <span className="block truncate text-xs text-muted-foreground">
              {department.path}
            </span>
          </Link>
          {children.length > 0 && (
            <span className="shrink-0 text-xs text-muted-foreground">
              Подразделений: {children.length}
            </span>
          )}
        </div>
        {children.length > 0 && isExpanded && (
          <ul className="space-y-1">
            {children.map((child) =>
              renderDepartmentTree(child, level + 1),
            )}
          </ul>
        )}
      </li>
    );
  };

  return (
    <div className="mx-auto max-w-4xl">
      <Link href="/locations" className="mb-6 inline-flex">
        <Button variant="ghost" size="sm">
          <ArrowLeft aria-hidden="true" />К списку офисов
        </Button>
      </Link>

      {error ? (
        <div className="rounded-xl border border-destructive/30 bg-destructive/5 px-6 py-10 text-center">
          <p className="font-medium text-destructive">{error}</p>
        </div>
      ) : isLoading ? (
        <div className="h-72 animate-pulse rounded-xl border bg-muted/40" />
      ) : location ? (
        <>
          <header className="mb-8 flex flex-wrap items-end justify-between gap-4">
            <div>
              <p className="text-sm font-medium text-primary">Офис</p>
              <h1 className="mt-2 text-3xl font-semibold tracking-tight sm:text-4xl">
                {location.name}
              </h1>
            </div>
            <div className="flex flex-wrap gap-2">
              <EntityStatisticsDialog
                entityId={location.id}
                entityName={location.name}
                entityType="office"
              />
              {!location.deletedAt && <EditLocationDialog location={location} />}
              {location.deletedAt ? (
                <RestoreLocationDialog
                  locationId={location.id}
                  locationName={location.name}
                />
              ) : (
                <DeleteLocationDialog
                  locationId={location.id}
                  locationName={location.name}
                />
              )}
            </div>
          </header>

          <Card>
            <CardHeader>
              <span
                className={`mb-3 flex size-12 items-center justify-center rounded-xl ${
                  location.deletedAt
                    ? "bg-muted/50 text-muted-foreground/60"
                    : "bg-primary/10 text-primary"
                }`}
              >
                <Building2 aria-hidden="true" className="size-6" />
              </span>
              <CardTitle>Информация об офисе</CardTitle>
              <CardDescription>Адрес и связанные подразделения</CardDescription>
            </CardHeader>
            <CardContent className="space-y-6">
              <div>
                <p className="text-sm font-medium text-muted-foreground">
                  Адрес
                </p>
                <p className="mt-1">{location.address}</p>
              </div>

              <div>
                <button
                  type="button"
                  disabled={location.departmentIds.length === 0}
                  aria-expanded={isDepartmentsExpanded}
                  aria-controls="location-departments"
                  onClick={() => void toggleDepartments()}
                  className="mb-3 flex w-full items-center gap-2 text-left disabled:cursor-not-allowed disabled:opacity-50"
                >
                  <Network
                    aria-hidden="true"
                    className="size-4 text-muted-foreground"
                  />
                  <span className="text-sm font-medium text-muted-foreground">
                    Департаменты ({location.departmentIds.length})
                  </span>
                  {location.departmentIds.length > 0 && (
                    <ChevronDown
                      aria-hidden="true"
                      className={`ml-auto size-4 text-muted-foreground transition-transform ${
                        isDepartmentsExpanded ? "rotate-180" : ""
                      }`}
                    />
                  )}
                </button>
                <div
                  id="location-departments"
                  hidden={!isDepartmentsExpanded}
                  className="space-y-2"
                >
                  {isDepartmentsLoading ? (
                    <p className="text-sm text-muted-foreground">
                      Загружаем департаменты…
                    </p>
                  ) : (
                    <>
                      {departments.length > 0 ? (
                        <ul className="space-y-1 overflow-hidden rounded-xl border bg-card">
                          {(departmentsByParentId[""] ?? []).map(
                            (department) => renderDepartmentTree(department, 0),
                          )}
                        </ul>
                      ) : (
                        <p className="text-sm text-muted-foreground">
                          Связанные департаменты отсутствуют.
                        </p>
                      )}
                      {departmentsError && (
                        <p role="alert" className="text-sm text-destructive">
                          {departmentsError}
                        </p>
                      )}
                    </>
                  )}
                </div>
              </div>
            </CardContent>
          </Card>
        </>
      ) : null}
    </div>
  );
}
