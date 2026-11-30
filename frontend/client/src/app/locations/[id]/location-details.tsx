"use client";

import Link from "next/link";
import { use, useMemo, useState } from "react";
import { useQueries, useQuery } from "@tanstack/react-query";
import { ArrowLeft, Building2, ChevronDown, Network } from "lucide-react";
import { DepartmentsApi } from "@/entities/departments/api";
import { LocationsApi } from "@/entities/locations/api";
import DeleteLocationDialog from "@/features/locations-manage/delete-location-dialog";
import EditLocationDialog from "@/features/locations-manage/edit-location-dialog";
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
}: {
  params: Promise<{ id: string }>;
}) {
  const { id } = use(params);
  const [isDepartmentsExpanded, setIsDepartmentsExpanded] = useState(false);

  const locationQuery = useQuery({
    queryKey: ["locations", "details", id],
    queryFn: () => LocationsApi.getLocationById(id),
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
              <EditLocationDialog location={location} />
              <DeleteLocationDialog
                locationId={location.id}
                locationName={location.name}
              />
            </div>
          </header>

          <Card>
            <CardHeader>
              <span className="mb-3 flex size-12 items-center justify-center rounded-xl bg-primary/10 text-primary">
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
                        <ul className="overflow-hidden rounded-xl border bg-card">
                          {departments.map((department) => (
                            <li
                              key={department.id}
                              className="flex items-center gap-2 border-b py-2 last:border-b-0"
                            >
                              <span
                                aria-hidden="true"
                                className="size-6 shrink-0"
                              />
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
                              {!!department.childsIds?.length && (
                                <span className="shrink-0 text-xs text-muted-foreground">
                                  Подразделений: {department.childsIds.length}
                                </span>
                              )}
                            </li>
                          ))}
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
