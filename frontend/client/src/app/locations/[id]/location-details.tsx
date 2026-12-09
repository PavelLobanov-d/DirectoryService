"use client";

import Link from "next/link";
import Image from "next/image";
import { use, useMemo, useRef, useState } from "react";
import {
  useMutation,
  useQueries,
  useQuery,
  useQueryClient,
} from "@tanstack/react-query";
import {
  ArrowLeft,
  Building2,
  ChevronDown,
  ChevronRight,
  ImagePlus,
  Network,
  RefreshCw,
  Trash2,
} from "lucide-react";
import { DepartmentsApi } from "@/entities/departments/api";
import type { GetDepartmentResponse } from "@/entities/departments/types";
import { LocationsApi } from "@/entities/locations/api";
import { getApiErrorMessage } from "@/shared/api/get-api-error-message";
import DeleteLocationDialog from "@/features/locations-manage/delete-location-dialog";
import EditLocationDialog from "@/features/locations-manage/edit-location-dialog";
import RestoreLocationDialog from "@/features/locations-manage/restore-location-dialog";
import EntityStatisticsDialog from "@/features/statistics/entity-statistics-dialog";
import { Button, buttonVariants } from "@/shared/components/ui/button";
import {
  Card,
  CardContent,
  CardDescription,
  CardHeader,
  CardTitle,
} from "@/shared/components/ui/card";
import type { LocationAttachmentResponse } from "@/entities/locations/types";

const ALLOWED_OFFICE_PHOTO_TYPES = [
  "image/jpeg",
  "image/png",
  "image/webp",
];
const MAX_OFFICE_PHOTO_SIZE = 10 * 1024 * 1024;

function isValidOfficePhoto(file: File): boolean {
  return (
    ALLOWED_OFFICE_PHOTO_TYPES.includes(file.type) &&
    file.size > 0 &&
    file.size <= MAX_OFFICE_PHOTO_SIZE
  );
}

function getAvailabilityMessage(
  availability: LocationAttachmentResponse["availability"],
): string {
  switch (availability) {
    case "NoContentUrl":
      return "Файл ещё не готов. Ссылка появится позже.";
    case "Missing":
      return "Файл не найден в File Service.";
    case "Unavailable":
      return "Файл временно недоступен.";
    default:
      return "Изображение недоступно.";
  }
}

export default function LocationDetails({
  params,
  isDeleted,
}: {
  params: Promise<{ id: string }>;
  isDeleted: boolean;
}) {
  const { id } = use(params);
  const queryClient = useQueryClient();
  const imageInputRef = useRef<HTMLInputElement>(null);
  const [isDepartmentsExpanded, setIsDepartmentsExpanded] = useState(false);
  const [imageSelectionError, setImageSelectionError] = useState<string | null>(
    null,
  );
  const [replaceSelectionError, setReplaceSelectionError] = useState<
    string | null
  >(null);
  const [expandedDepartmentIds, setExpandedDepartmentIds] = useState<
    Set<string>
  >(new Set());

  const uploadImages = useMutation({
    mutationFn: async (files: File[]) => {
      for (const file of files) {
        await LocationsApi.uploadImage(id, file);
      }
    },
    onSettled: async () => {
      await queryClient.invalidateQueries({
        queryKey: ["locations", "details", id, isDeleted],
      });
    },
  });
  const deleteImage = useMutation({
    mutationFn: (attachmentId: string) =>
      LocationsApi.deleteAttachment(id, attachmentId),
    onSettled: async () => {
      await queryClient.invalidateQueries({
        queryKey: ["locations", "details", id, isDeleted],
      });
    },
  });
  const replaceImage = useMutation({
    mutationFn: ({
      attachmentId,
      file,
    }: {
      attachmentId: string;
      file: File;
    }) => LocationsApi.replaceImage(id, attachmentId, file),
    onSettled: async () => {
      await queryClient.invalidateQueries({
        queryKey: ["locations", "details", id, isDeleted],
      });
    },
  });

  const locationQuery = useQuery({
    queryKey: ["locations", "details", id, isDeleted],
    queryFn: () => LocationsApi.getLocationById(id, isDeleted),
  });
  const location = locationQuery.data;
  const locationIconUrl = location?.attachments.find(
    (attachment) =>
      attachment.availability === "Available" && attachment.contentUrl,
  )?.contentUrl;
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
                {locationIconUrl ? (
                  <Image
                    src={locationIconUrl}
                    alt=""
                    aria-hidden="true"
                    width={48}
                    height={48}
                    unoptimized
                    className="size-12 rounded-xl object-cover"
                  />
                ) : (
                  <Building2 aria-hidden="true" className="size-6" />
                )}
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
                <div className="mb-3 flex flex-wrap items-center justify-between gap-2">
                  <p className="text-sm font-medium text-muted-foreground">
                    Фотографии офиса
                  </p>
                  {!location.deletedAt && (
                    <>
                      <input
                        ref={imageInputRef}
                        type="file"
                        accept="image/jpeg,image/png,image/webp"
                        multiple
                        className="sr-only"
                        aria-label="Выбрать фотографии офиса"
                        disabled={uploadImages.isPending || replaceImage.isPending}
                        onChange={(event) => {
                          const files = Array.from(
                            event.currentTarget.files ?? [],
                          );
                          event.currentTarget.value = "";
                          const invalidFile = files.find(
                            (file) => !isValidOfficePhoto(file),
                          );

                          if (invalidFile) {
                            uploadImages.reset();
                            setImageSelectionError(
                              "Допустимы JPEG, PNG и WebP размером не более 10 МБ.",
                            );
                            return;
                          }

                          setImageSelectionError(null);
                          if (files.length > 0) {
                            uploadImages.mutate(files);
                          }
                        }}
                      />
                      <Button
                        type="button"
                        variant="outline"
                        size="sm"
                        onClick={() => {
                          setImageSelectionError(null);
                          imageInputRef.current?.click();
                        }}
                        disabled={
                          uploadImages.isPending || replaceImage.isPending
                        }
                      >
                        <ImagePlus aria-hidden="true" />
                        {uploadImages.isPending
                          ? "Загружаем…"
                          : "Добавить изображения"}
                      </Button>
                    </>
                  )}
                </div>
                {location.attachments.length > 0 ? (
                  <ul className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
                    {location.attachments.map((attachment) => (
                      <li
                        key={attachment.id}
                        className="overflow-hidden rounded-xl border bg-card"
                      >
                        {attachment.availability === "Available" &&
                        attachment.contentUrl ? (
                          <Image
                            src={attachment.contentUrl}
                            alt={`${location.name}: ${attachment.fileName}`}
                            width={640}
                            height={360}
                            loading="lazy"
                            unoptimized
                            className="aspect-video w-full object-cover"
                          />
                        ) : (
                          <div className="flex aspect-video items-center justify-center bg-muted/40 px-4 text-center text-sm text-muted-foreground">
                            {getAvailabilityMessage(attachment.availability)}
                          </div>
                        )}
                        <div className="flex items-center justify-between gap-2 p-3">
                          <div className="min-w-0">
                            <span className="block truncate text-sm">
                              {attachment.fileName}
                            </span>
                            {attachment.isMetadataStale && (
                              <span className="block text-xs text-amber-700">
                                Данные обновлены
                              </span>
                            )}
                          </div>
                          {!location.deletedAt && (
                            <div className="flex shrink-0 items-center gap-1">
                              <label
                                className={`${buttonVariants({
                                  variant: "ghost",
                                  size: "icon-sm",
                                })} ${
                                  replaceImage.isPending || deleteImage.isPending
                                    ? "pointer-events-none opacity-50"
                                    : "cursor-pointer"
                                }`}
                              >
                                <input
                                  type="file"
                                  accept="image/jpeg,image/png,image/webp"
                                  className="sr-only"
                                  aria-label={`Заменить изображение ${attachment.fileName}`}
                                  disabled={
                                    replaceImage.isPending ||
                                    deleteImage.isPending
                                  }
                                  onChange={(event) => {
                                    const file = event.currentTarget.files?.[0];
                                    event.currentTarget.value = "";

                                    if (!file) {
                                      return;
                                    }

                                    if (!isValidOfficePhoto(file)) {
                                      replaceImage.reset();
                                      setReplaceSelectionError(
                                        "Допустимы JPEG, PNG и WebP размером не более 10 МБ.",
                                      );
                                      return;
                                    }

                                    setReplaceSelectionError(null);
                                    replaceImage.mutate({
                                      attachmentId: attachment.id,
                                      file,
                                    });
                                  }}
                                />
                                <RefreshCw aria-hidden="true" />
                              </label>
                              <Button
                                type="button"
                                variant="ghost"
                                size="icon-sm"
                                aria-label={`Удалить изображение ${attachment.fileName}`}
                                disabled={
                                  deleteImage.isPending || replaceImage.isPending
                                }
                                onClick={() =>
                                  deleteImage.mutate(attachment.id)
                                }
                              >
                                <Trash2 aria-hidden="true" />
                              </Button>
                            </div>
                          )}
                        </div>
                      </li>
                    ))}
                  </ul>
                ) : (
                  <p className="text-sm text-muted-foreground">
                    Фотографии не добавлены.
                  </p>
                )}
                {uploadImages.isError && (
                  <p role="alert" className="mt-2 text-sm text-destructive">
                    {getApiErrorMessage(
                      uploadImages.error,
                      "Не удалось загрузить изображение.",
                    )}
                  </p>
                )}
                {deleteImage.isError && (
                  <p role="alert" className="mt-2 text-sm text-destructive">
                    {getApiErrorMessage(
                      deleteImage.error,
                      "Не удалось удалить изображение.",
                    )}
                  </p>
                )}
                {replaceImage.isError && (
                  <p role="alert" className="mt-2 text-sm text-destructive">
                    {getApiErrorMessage(
                      replaceImage.error,
                      "Не удалось заменить изображение.",
                    )}
                  </p>
                )}
                {replaceSelectionError && (
                  <p role="alert" className="mt-2 text-sm text-destructive">
                    {replaceSelectionError}
                  </p>
                )}
                {imageSelectionError && (
                  <p role="alert" className="mt-2 text-sm text-destructive">
                    {imageSelectionError}
                  </p>
                )}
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
