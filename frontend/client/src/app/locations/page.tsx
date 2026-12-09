"use client";

import Link from "next/link";
import Image from "next/image";
import { usePathname, useRouter, useSearchParams } from "next/navigation";
import { Suspense, useEffect, useMemo, useRef, useState } from "react";
import { useInfiniteQuery, useQueries } from "@tanstack/react-query";
import { Building2, Search } from "lucide-react";
import { LocationsApi } from "@/entities/locations/api";
import { Button } from "@/shared/components/ui/button";
import { Input } from "@/shared/components/ui/input";
import {
  Card,
  CardDescription,
  CardHeader,
  CardTitle,
} from "@/shared/components/ui/card";
import CreateLocationDialog from "@/features/locations-manage/create-location-dialog";
import DepartmentFilterTree from "@/features/locations-manage/department-filter-tree";

const PAGE_SIZE = 12;

export default function LocationsPage() {
  return (
    <Suspense
      fallback={
        <div
          role="status"
          className="mx-auto max-w-6xl py-10 text-sm text-muted-foreground"
        >
          Загружаем офисы…
        </div>
      }
    >
      <LocationsPageContent />
    </Suspense>
  );
}

function LocationsPageContent() {
  const [search, setSearch] = useState("");
  const [debouncedSearch, setDebouncedSearch] = useState("");
  const loadMoreRef = useRef<HTMLDivElement>(null);
  const pathname = usePathname();
  const router = useRouter();
  const searchParams = useSearchParams();
  const selectedDepartmentIds = useMemo(
    () =>
      Array.from(
        new Set(
          searchParams
            .getAll("departmentIds")
            .flatMap((value) => value.split(","))
            .map((id) => id.trim())
            .filter(Boolean),
        ),
      ),
    [searchParams],
  );
  const showDeleted = searchParams.get("isDeleted") === "true";

  const updateDepartmentSelection = (departmentIds: string[]) => {
    const params = new URLSearchParams(searchParams.toString());
    if (departmentIds.length > 0) {
      params.set("departmentIds", [...new Set(departmentIds)].join(","));
    } else {
      params.delete("departmentIds");
    }

    updateUrl(params);
  };

  const updateShowDeleted = (isChecked: boolean) => {
    const params = new URLSearchParams(searchParams.toString());
    if (isChecked) {
      params.set("isDeleted", "true");
    } else {
      params.delete("isDeleted");
    }

    updateUrl(params);
  };

  const updateUrl = (params: URLSearchParams) => {
    const queryString = params.toString();
    router.replace(queryString ? `${pathname}?${queryString}` : pathname, {
      scroll: false,
    });
  };

  useEffect(() => {
    const timeoutId = window.setTimeout(() => {
      setDebouncedSearch(search.trim());
    }, 500);

    return () => window.clearTimeout(timeoutId);
  }, [search]);

  const departmentIdsForQuery = [...selectedDepartmentIds].sort();
  const locationsQuery = useInfiniteQuery({
    queryKey: [
      "locations",
      "list",
      debouncedSearch,
      departmentIdsForQuery,
      showDeleted,
    ],
    initialPageParam: 1,
    queryFn: ({ pageParam }) =>
      LocationsApi.getLocations({
        search: debouncedSearch || null,
        departmentIds: departmentIdsForQuery,
        isDeleted: showDeleted ? true : null,
        sortBy: "name",
        sortDir: "asc",
        page: pageParam,
        pageSize: PAGE_SIZE,
      }),
    getNextPageParam: (lastPage) =>
      lastPage.page * lastPage.pageSize < lastPage.totalCount
        ? lastPage.page + 1
        : undefined,
  });
  const {
    fetchNextPage,
    hasNextPage,
    isFetchingNextPage,
    isFetchNextPageError,
  } = locationsQuery;

  const locations =
    locationsQuery.data?.pages.flatMap((page) => page.items) ?? [];
  const locationImageQueries = useQueries({
    queries: locations.map((location) => {
      const isDeleted = Boolean(location.deletedAt);

      return {
        queryKey: ["locations", "details", location.id, isDeleted],
        queryFn: () => LocationsApi.getLocationById(location.id, isDeleted),
        select: (details: Awaited<ReturnType<typeof LocationsApi.getLocationById>>) =>
          details.attachments.find(
            (attachment) =>
              attachment.availability === "Available" && attachment.contentUrl,
          )?.contentUrl ?? null,
      };
    }),
  });
  const totalCount = locationsQuery.data?.pages[0]?.totalCount ?? 0;
  const isLoading = locationsQuery.isLoading;
  const error =
    locationsQuery.error instanceof Error ? locationsQuery.error.message : null;

  useEffect(() => {
    const target = loadMoreRef.current;
    if (!target || !hasNextPage || isFetchingNextPage || isFetchNextPageError) {
      return;
    }

    const observer = new IntersectionObserver(
      ([entry]) => {
        if (entry.isIntersecting) {
          void fetchNextPage({ cancelRefetch: false });
        }
      },
      { rootMargin: "200px" },
    );

    observer.observe(target);
    return () => observer.disconnect();
  }, [fetchNextPage, hasNextPage, isFetchingNextPage, isFetchNextPageError]);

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

      <div className="mb-5 grid items-start gap-4 lg:grid-cols-[minmax(0,1fr)_minmax(20rem,0.8fr)]">
        <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
          <div className="w-full space-y-2 sm:max-w-sm">
            <div className="relative">
              <Search
                aria-hidden="true"
                className="absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground"
              />
              <Input
                value={search}
                onChange={(event) => setSearch(event.target.value)}
                placeholder="Поиск по названию или адресу"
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
          <div className="flex items-center justify-between gap-3">
            <span className="text-sm text-muted-foreground">
              Найдено: {totalCount}
            </span>
            <CreateLocationDialog />
          </div>
        </div>
        <DepartmentFilterTree
          selectedDepartmentIds={selectedDepartmentIds}
          onSelectionChange={updateDepartmentSelection}
        />
      </div>

      {locationsQuery.isError && !locationsQuery.data ? (
        <div className="rounded-xl border border-destructive/30 bg-destructive/5 px-6 py-10 text-center">
          <p className="font-medium text-destructive">
            {error ?? "Не удалось загрузить офисы."}
          </p>
          <p className="mt-2 text-sm text-muted-foreground">
            Проверьте, что backend доступен через /api.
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
          {locations.map((location, index) => {
            const imageUrl = locationImageQueries[index]?.data;

            return (
              <Link
                key={location.id}
                href={
                  location.deletedAt
                    ? `/locations/${location.id}?isDeleted=true`
                    : `/locations/${location.id}`
                }
                className="rounded-xl focus-visible:outline-2 focus-visible:outline-offset-4 focus-visible:outline-ring"
              >
                <Card className="h-full transition-colors hover:bg-accent/40">
                  <CardHeader>
                    <span
                      className={`mb-2 flex size-10 items-center justify-center rounded-lg ${
                        location.deletedAt
                          ? "bg-muted/50 text-muted-foreground/60"
                          : "bg-primary/10 text-primary"
                      }`}
                    >
                      {imageUrl ? (
                        <Image
                          src={imageUrl}
                          alt=""
                          aria-hidden="true"
                          width={40}
                          height={40}
                          unoptimized
                          className="size-10 rounded-lg object-cover"
                        />
                      ) : (
                        <Building2 aria-hidden="true" className="size-5" />
                      )}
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
            );
          })}
        </div>
      )}

      {hasNextPage && (
        <div className="mt-6 flex min-h-8 flex-col items-center justify-center">
          <div ref={loadMoreRef} aria-hidden="true" className="h-px" />
          {isFetchingNextPage && (
            <p role="status" className="text-sm text-muted-foreground">
              Загружаем офисы…
            </p>
          )}
          {isFetchNextPageError && (
            <div className="flex flex-col items-center gap-2">
              <p role="alert" className="text-sm text-destructive">
                {error ?? "Не удалось загрузить следующие офисы."}
              </p>
              <Button variant="outline" onClick={() => void fetchNextPage()}>
                Повторить загрузку
              </Button>
            </div>
          )}
        </div>
      )}
    </div>
  );
}
