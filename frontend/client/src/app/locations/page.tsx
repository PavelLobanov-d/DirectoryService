"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { useQuery } from "@tanstack/react-query";
import { Building2, ChevronLeft, ChevronRight, Search } from "lucide-react";
import { LocationsApi } from "@/entities/locations/api";
import type {
  GetLocationsRequest,
} from "@/entities/locations/types";
import { Button } from "@/shared/components/ui/button";
import { Input } from "@/shared/components/ui/input";
import {
  Card,
  CardDescription,
  CardHeader,
  CardTitle,
} from "@/shared/components/ui/card";
import CreateLocationDialog from "@/features/locations-manage/create-location-dialog";

const PAGE_SIZE = 12;

export default function LocationsPage() {
  const [search, setSearch] = useState("");
  const [debouncedSearch, setDebouncedSearch] = useState("");
  const [page, setPage] = useState(1);

  useEffect(() => {
    const timeoutId = window.setTimeout(() => {
      setDebouncedSearch(search.trim());
    }, 250);

    return () => window.clearTimeout(timeoutId);
  }, [search]);

  const params: GetLocationsRequest = {
    search: debouncedSearch || null,
    sortBy: "name",
    sortDir: "asc",
    page,
    pageSize: PAGE_SIZE,
  };

  const locationsQuery = useQuery({
    queryKey: ["locations", "list", params],
    queryFn: () => LocationsApi.getLocations(params),
  });

  const locations = locationsQuery.data?.items ?? [];
  const totalCount = locationsQuery.data?.totalCount ?? 0;
  const isLoading = locationsQuery.isLoading;
  const error =
    locationsQuery.error instanceof Error
      ? locationsQuery.error.message
      : null;

  const totalPages = Math.max(1, Math.ceil(totalCount / PAGE_SIZE));

  return (
    <div className="mx-auto max-w-6xl">
      <header className="mb-8">
        <p className="text-sm font-medium text-primary">Справочник</p>
        <h1 className="mt-2 text-3xl font-semibold tracking-tight sm:text-4xl">
          Офисы
        </h1>
        <p className="mt-3 max-w-2xl text-sm leading-6 text-muted-foreground sm:text-base">
          Список офисов организации и количество связанных департаментов.
        </p>
      </header>

      <div className="mb-5 flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div className="relative w-full sm:max-w-sm">
          <Search
            aria-hidden="true"
            className="absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground"
          />
          <Input
            value={search}
            onChange={(event) => {
              setSearch(event.target.value);
              setPage(1);
            }}
            placeholder="Поиск по названию или адресу"
            className="pl-9"
          />
        </div>
        <div className="flex items-center justify-between gap-3">
          <span className="text-sm text-muted-foreground">
            Найдено: {totalCount}
          </span>
          <CreateLocationDialog />
        </div>
      </div>

      {error ? (
        <div className="rounded-xl border border-destructive/30 bg-destructive/5 px-6 py-10 text-center">
          <p className="font-medium text-destructive">{error}</p>
          <p className="mt-2 text-sm text-muted-foreground">
            Проверьте, что backend запущен на localhost:5155.
          </p>
        </div>
      ) : isLoading ? (
        <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
          {Array.from({ length: 6 }).map((_, index) => (
            <div
              key={index}
              className="h-36 animate-pulse rounded-xl border bg-muted/40"
            />
          ))}
        </div>
      ) : locations.length === 0 ? (
        <div className="flex min-h-72 flex-col items-center justify-center rounded-xl border px-6 text-center">
          <div className="mb-4 flex size-12 items-center justify-center rounded-xl bg-primary/10 text-primary">
            <Building2 aria-hidden="true" className="size-6" />
          </div>
          <h2 className="font-semibold">Офисы не найдены</h2>
          <p className="mt-2 max-w-md text-sm text-muted-foreground">
            Измените поисковый запрос или проверьте данные в справочнике.
          </p>
        </div>
      ) : (
        <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
          {locations.map((location) => (
            <Link
              key={location.id}
              href={`/locations/${location.id}`}
              className="rounded-xl focus-visible:outline-2 focus-visible:outline-offset-4 focus-visible:outline-ring"
            >
              <Card className="h-full transition-colors hover:bg-accent/40">
                <CardHeader>
                  <span className="mb-2 flex size-10 items-center justify-center rounded-lg bg-primary/10 text-primary">
                    <Building2 aria-hidden="true" className="size-5" />
                  </span>
                  <CardTitle>{location.name}</CardTitle>
                  <CardDescription className="leading-6">
                    {location.address}
                  </CardDescription>
                  <p className="pt-2 text-xs text-muted-foreground">
                    Департаментов: {location.departmentCount}
                  </p>
                </CardHeader>
              </Card>
            </Link>
          ))}
        </div>
      )}

      {!error && totalCount > 0 && (
        <div className="mt-6 flex items-center justify-between">
          <Button
            variant="outline"
            onClick={() => setPage((current) => Math.max(1, current - 1))}
            disabled={page === 1 || isLoading}
          >
            <ChevronLeft aria-hidden="true" />
            Назад
          </Button>
          <span className="text-sm text-muted-foreground">
            Страница {page} из {totalPages}
          </span>
          <Button
            variant="outline"
            onClick={() =>
              setPage((current) => Math.min(totalPages, current + 1))
            }
            disabled={page >= totalPages || isLoading}
          >
            Далее
            <ChevronRight aria-hidden="true" />
          </Button>
        </div>
      )}
    </div>
  );
}
