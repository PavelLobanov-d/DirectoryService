"use client";

import Link from "next/link";
import {
  Fragment,
  useMemo,
  useState,
  type FormEvent,
} from "react";
import {
  useMutation,
  useQueries,
  useQuery,
  useQueryClient,
} from "@tanstack/react-query";
import {
  ArrowLeft,
  BriefcaseBusiness,
  Building2,
  ChevronDown,
  ChevronRight,
  Check,
  Network,
  Pencil,
} from "lucide-react";
import { DepartmentsApi } from "@/entities/departments/api";
import { getApiErrorMessage } from "@/shared/api/get-api-error-message";
import type {
  DepartmentTreeItemResponse,
  UpdateDepartmentDto,
} from "@/entities/departments/types";
import { LocationsApi } from "@/entities/locations/api";
import { PositionsApi } from "@/entities/positions/api";
import type { GetPositionMatrixResponse } from "@/entities/positions/types";
import { Button } from "@/shared/components/ui/button";
import { Input } from "@/shared/components/ui/input";
import ChangeDepartmentParentDialog from "@/features/departments-manage/change-department-parent-dialog";
import ChangeDepartmentLocationsDialog from "@/features/departments-manage/change-department-locations-dialog";
import ChangeDepartmentChiefDialog from "@/features/departments-manage/change-department-chief-dialog";
import ChangeDepartmentPositionsDialog from "@/features/departments-manage/change-department-positions-dialog";
import DeleteDepartmentDialog from "@/features/departments-manage/delete-department-dialog";
import RestoreDepartmentDialog from "@/features/departments-manage/restore-department-dialog";
import EntityStatisticsDialog from "@/features/statistics/entity-statistics-dialog";
import {
  Card,
  CardAction,
  CardContent,
  CardDescription,
  CardHeader,
  CardTitle,
} from "@/shared/components/ui/card";

export default function DepartmentDetails({
  id,
  initialIncludeDeleted,
}: {
  id: string;
  initialIncludeDeleted: boolean;
}) {
  const queryClient = useQueryClient();
  const [expandedDepartmentIds, setExpandedDepartmentIds] = useState<
    Set<string>
  >(new Set());
  const [includeDeleted, setIncludeDeleted] = useState(initialIncludeDeleted);
  const [expandedPositionIds, setExpandedPositionIds] = useState<Set<string>>(
    new Set(),
  );
  const [isPositionsExpanded, setIsPositionsExpanded] = useState(false);
  const [isEditMode, setIsEditMode] = useState(false);
  const [nameDraft, setNameDraft] = useState("");
  const [slugDraft, setSlugDraft] = useState("");
  const [fieldErrors, setFieldErrors] = useState<{
    name?: string;
    slug?: string;
  }>({});

  const departmentQuery = useQuery({
    queryKey: ["departments", "details", id],
    queryFn: () => DepartmentsApi.getById(id),
  });
  const childrenQuery = useQuery({
    queryKey: ["departments", "children", id, includeDeleted],
    queryFn: () => DepartmentsApi.getChildren(id, includeDeleted),
  });
  const ancestorsQuery = useQuery({
    queryKey: ["departments", "ancestors", id],
    queryFn: () => DepartmentsApi.getAncestors(id),
  });

  const department = departmentQuery.data;
  const currentSlug = department?.path.split(".").pop() ?? "";
  const children = childrenQuery.data ?? [];
  const parent = department?.parentId
    ? ancestorsQuery.data?.find(
        (ancestor) => ancestor.id === department.parentId,
      ) ?? null
    : null;
  const isLoading =
    departmentQuery.isLoading ||
    childrenQuery.isLoading ||
    ancestorsQuery.isLoading;
  const error = departmentQuery.error
    ? getApiErrorMessage(
        departmentQuery.error,
        "Не удалось загрузить департамент.",
      )
    : childrenQuery.error
      ? getApiErrorMessage(
          childrenQuery.error,
          "Не удалось загрузить дочерние департаменты.",
        )
      : ancestorsQuery.error
        ? getApiErrorMessage(
            ancestorsQuery.error,
            "Не удалось загрузить родительские департаменты.",
          )
        : null;

  const updateDepartment = useMutation({
    mutationFn: (updates: UpdateDepartmentDto) =>
      DepartmentsApi.updateDepartment(id, updates),
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ["departments"] }),
        queryClient.invalidateQueries({
          queryKey: ["statistics", "department", id],
        }),
      ]);
    },
  });

  const locationIds = useMemo(
    () => department?.locationsIds ?? [],
    [department?.locationsIds],
  );
  const locationQueries = useQueries({
    queries: locationIds.map((locationId) => ({
      queryKey: ["locations", "details", locationId],
      queryFn: () => LocationsApi.getLocationById(locationId),
    })),
  });
  const locations = locationQueries.flatMap((query) =>
    query.data ? [query.data] : [],
  );
  const locationsError =
    locationQueries.some((query) => query.isError)
      ? "Не удалось загрузить названия некоторых офисов."
      : null;

  const chiefPositionQuery = useQuery({
    queryKey: ["positions", "details", department?.chiefPositionId],
    queryFn: () =>
      PositionsApi.getById(department!.chiefPositionId as string),
    enabled: Boolean(department?.chiefPositionId),
  });
  const chiefPosition = chiefPositionQuery.data ?? null;
  const chiefPositionError =
    department?.chiefPositionId && chiefPositionQuery.isError
      ? "Не удалось загрузить название должности."
      : null;

  const positionIds = useMemo(
    () => (isPositionsExpanded ? (department?.positionsIds ?? []) : []),
    [department?.positionsIds, isPositionsExpanded],
  );
  const positionQueries = useQueries({
    queries: positionIds.map((positionId) => ({
      queryKey: ["positions", "details", positionId],
      queryFn: () => PositionsApi.getById(positionId),
    })),
  });
  const positions = positionQueries.flatMap((query) =>
    query.data ? [query.data] : [],
  );
  const isPositionsLoading = positionQueries.some((query) => query.isLoading);
  const positionsError = positionQueries.some((query) => query.isError)
    ? "Не удалось загрузить названия некоторых должностей."
    : null;

  const expandedPositionIdsList = useMemo(
    () => Array.from(expandedPositionIds),
    [expandedPositionIds],
  );
  const positionChildQueries = useQueries({
    queries: expandedPositionIdsList.map((positionId) => ({
      queryKey: ["positions", "children", positionId],
      queryFn: () => PositionsApi.getChildren(positionId),
    })),
  });
  const positionChildrenById = useMemo(
    () =>
      expandedPositionIdsList.reduce<
        Record<string, GetPositionMatrixResponse[]>
      >((result, positionId, index) => {
        const data = positionChildQueries[index]?.data;
        if (data) {
          result[positionId] = data;
        }
        return result;
      }, {}),
    [expandedPositionIdsList, positionChildQueries],
  );
  const loadingPositionIds = useMemo(
    () =>
      new Set(
        expandedPositionIdsList.filter(
          (_, index) => positionChildQueries[index]?.isLoading,
        ),
      ),
    [expandedPositionIdsList, positionChildQueries],
  );
  const positionChildrenError = positionChildQueries.some(
    (query) => query.isError,
  )
    ? "Не удалось загрузить подчинённые должности"
    : null;

  const togglePosition = (positionId: string) => {
    if (expandedPositionIds.has(positionId)) {
      setExpandedPositionIds((current) => {
        const next = new Set(current);
        next.delete(positionId);
        return next;
      });
      return;
    }

    setExpandedPositionIds((current) => new Set(current).add(positionId));
  };

  const renderPositionTree = (
    position: GetPositionMatrixResponse,
    level: number,
  ): React.ReactNode => {
    const expanded = expandedPositionIds.has(position.id);
    const loading = loadingPositionIds.has(position.id);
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
            aria-expanded={expanded}
            aria-label={`${expanded ? "Свернуть" : "Раскрыть"} ${position.name}`}
            onClick={() => void togglePosition(position.id)}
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
            href={`/positions/${position.id}`}
            className="min-w-0 flex-1 text-sm text-primary hover:underline"
          >
            {position.name}
          </Link>
          <span className="shrink-0 text-xs text-muted-foreground">
            {loading
              ? "Загрузка…"
              : hasChildren
                ? `Подчинённых: ${position.childsIds.length}`
                : ""}
          </span>
        </div>
        {expanded &&
          (positionChildrenById[position.id] ?? []).map((child) =>
            renderPositionTree(child, level + 1),
          )}
      </Fragment>
    );
  };

  const expandedDepartmentIdsList = useMemo(
    () => Array.from(expandedDepartmentIds),
    [expandedDepartmentIds],
  );
  const departmentChildQueries = useQueries({
    queries: expandedDepartmentIdsList.map((departmentId) => ({
      queryKey: ["departments", "children", departmentId, includeDeleted],
      queryFn: () =>
        DepartmentsApi.getChildren(departmentId, includeDeleted),
    })),
  });
  const childrenById = useMemo(
    () =>
      expandedDepartmentIdsList.reduce<
        Record<string, DepartmentTreeItemResponse[]>
      >((result, departmentId, index) => {
        const data = departmentChildQueries[index]?.data;
        if (data) {
          result[departmentId] = data;
        }
        return result;
      }, {}),
    [departmentChildQueries, expandedDepartmentIdsList],
  );
  const loadingDepartmentIds = useMemo(
    () =>
      new Set(
        expandedDepartmentIdsList.filter(
          (_, index) => departmentChildQueries[index]?.isLoading,
        ),
      ),
    [departmentChildQueries, expandedDepartmentIdsList],
  );
  const childrenError = departmentChildQueries.some((query) => query.isError)
    ? "Не удалось загрузить дочерние департаменты"
    : null;

  const toggleDepartment = (departmentId: string) => {
    if (expandedDepartmentIds.has(departmentId)) {
      setExpandedDepartmentIds((current) => {
        const next = new Set(current);
        next.delete(departmentId);
        return next;
      });
      return;
    }

    setExpandedDepartmentIds((current) => new Set(current).add(departmentId));
  };

  const renderDepartmentTree = (
    item: DepartmentTreeItemResponse,
    level: number,
  ): React.ReactNode => {
    const expanded = expandedDepartmentIds.has(item.id);
    const loading = loadingDepartmentIds.has(item.id);

    return (
      <Fragment key={item.id}>
        <div
          className="flex items-center gap-2 border-b py-2 last:border-b-0"
          style={{ paddingLeft: `${level * 24}px` }}
        >
          <button
            type="button"
            disabled={!item.hasChildren}
            aria-expanded={expanded}
            aria-label={`${expanded ? "Свернуть" : "Раскрыть"} ${item.name}`}
            onClick={() => void toggleDepartment(item.id)}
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
            href={`/departments/${item.id}?includeDeleted=${includeDeleted}`}
            className="min-w-0 flex-1 text-sm text-primary hover:underline"
          >
            {item.name}
          </Link>
          <span className="shrink-0 text-xs text-muted-foreground">
            {loading
              ? "Загрузка…"
              : item.hasChildren
                ? `Подразделений: ${item.childrenCount}`
                : ""}
          </span>
        </div>
        {expanded &&
          (childrenById[item.id] ?? []).map((child) =>
            renderDepartmentTree(child, level + 1),
          )}
      </Fragment>
    );
  };

  const togglePositions = () => {
    if (!department?.positionsIds?.length) {
      return;
    }
    setIsPositionsExpanded((current) => !current);
  };

  const toggleEditMode = () => {
    if (!department) {
      return;
    }

    if (isEditMode) {
      setNameDraft(department.name);
      setSlugDraft(currentSlug);
      setFieldErrors({});
      updateDepartment.reset();
    } else {
      setNameDraft(department.name);
      setSlugDraft(currentSlug);
      setFieldErrors({});
    }

    setIsEditMode((current) => !current);
  };

  const handleUpdateDepartment = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (!department) {
      return;
    }

    const newName = nameDraft.trim().replace(/\s+/g, " ");
    const newSlug = slugDraft.trim();
    const nextFieldErrors: { name?: string; slug?: string } = {};

    if (!newName) {
      nextFieldErrors.name = "Введите название департамента.";
    } else if (newName.length < 3 || newName.length > 150) {
      nextFieldErrors.name =
        "Название должно содержать от 3 до 150 символов.";
    }

    if (!newSlug) {
      nextFieldErrors.slug = "Введите slug.";
    } else if (newSlug.length > 150 || !/^[a-z0-9]+$/.test(newSlug)) {
      nextFieldErrors.slug =
        "Slug должен содержать только строчные латинские буквы и цифры (до 150 символов).";
    }

    setFieldErrors(nextFieldErrors);
    if (Object.keys(nextFieldErrors).length > 0) {
      return;
    }

    updateDepartment.mutate({
      newName: newName === department.name ? null : newName,
      newSlug: newSlug === currentSlug ? null : newSlug,
    });
  };

  const hasDepartmentChanges =
    Boolean(department) &&
    (nameDraft.trim() !== department?.name ||
      slugDraft.trim() !== currentSlug);

  return (
    <div className="mx-auto max-w-4xl">
      <Link href="/departments" className="mb-6 inline-flex">
        <Button variant="ghost" size="sm">
          <ArrowLeft aria-hidden="true" />
          К списку департаментов
        </Button>
      </Link>

      {error ? (
        <div
          role="alert"
          className="rounded-xl border border-destructive/30 bg-destructive/5 px-6 py-10 text-center"
        >
          <p className="font-medium text-destructive">{error}</p>
          <p className="mt-2 text-sm text-muted-foreground">
            Проверьте идентификатор департамента и доступность backend.
          </p>
        </div>
      ) : isLoading ? (
        <div className="h-72 animate-pulse rounded-xl border bg-muted/40" />
      ) : department ? (
        <>
          <header className="mb-8">
            <p className="text-sm font-medium text-primary">Департамент</p>
            {isEditMode && !department.deletedAt ? (
              <form
                onSubmit={handleUpdateDepartment}
                className="mt-4 max-w-xl space-y-4"
              >
                <div className="space-y-2">
                  <label htmlFor="department-name" className="text-sm font-medium">
                    Название
                  </label>
                  <Input
                    id="department-name"
                    value={nameDraft}
                    onChange={(event) => {
                      setNameDraft(event.target.value);
                      setFieldErrors((current) => ({
                        ...current,
                        name: undefined,
                      }));
                      updateDepartment.reset();
                    }}
                    aria-invalid={Boolean(fieldErrors.name)}
                    aria-describedby={
                      fieldErrors.name ? "department-name-error" : undefined
                    }
                    disabled={updateDepartment.isPending}
                  />
                  {fieldErrors.name && (
                    <p
                      id="department-name-error"
                      className="text-sm text-destructive"
                    >
                      {fieldErrors.name}
                    </p>
                  )}
                </div>
                <div className="space-y-2">
                  <label
                    htmlFor="department-slug"
                    className="text-sm font-medium"
                  >
                    Slug
                  </label>
                  <Input
                    id="department-slug"
                    value={slugDraft}
                    onChange={(event) => {
                      setSlugDraft(event.target.value);
                      setFieldErrors((current) => ({
                        ...current,
                        slug: undefined,
                      }));
                      updateDepartment.reset();
                    }}
                    aria-invalid={Boolean(fieldErrors.slug)}
                    aria-describedby={
                      fieldErrors.slug ? "department-slug-error" : undefined
                    }
                    disabled={updateDepartment.isPending}
                  />
                  {fieldErrors.slug && (
                    <p
                      id="department-slug-error"
                      className="text-sm text-destructive"
                    >
                      {fieldErrors.slug}
                    </p>
                  )}
                </div>
                {updateDepartment.isError && (
                  <p role="alert" className="text-sm text-destructive">
                    {getApiErrorMessage(
                      updateDepartment.error,
                      "Не удалось изменить департамент.",
                      "Департамент с таким названием или slug уже существует.",
                    )}
                  </p>
                )}
                <Button
                  type="submit"
                  disabled={
                    updateDepartment.isPending ||
                    !hasDepartmentChanges
                  }
                >
                  {updateDepartment.isPending
                    ? "Сохраняем…"
                    : "Сохранить название и slug"}
                </Button>
              </form>
            ) : (
              <h1 className="mt-2 text-3xl font-semibold tracking-tight sm:text-4xl">
                {department.name}
              </h1>
            )}
            <p className="mt-3 text-sm text-muted-foreground">
              Путь в структуре: {department.path}
            </p>
          </header>

          <Card>
            <CardHeader className="grid-cols-[1fr_auto] items-center">
              <div className="flex min-w-0 items-center gap-3">
                <span
                  className={`flex size-12 shrink-0 items-center justify-center rounded-xl ${
                    department.deletedAt
                      ? "bg-muted/50 text-muted-foreground/60"
                      : "bg-primary/10 text-primary"
                  }`}
                >
                  <Building2 aria-hidden="true" className="size-6" />
                </span>
                <div className="min-w-0 space-y-1">
                  <CardTitle>Информация о департаменте</CardTitle>
                  <CardDescription>
                    Идентификатор: {department.id}
                  </CardDescription>
                </div>
              </div>
              <CardAction className="row-span-1 flex flex-wrap items-center justify-end gap-2 self-center">
                <EntityStatisticsDialog
                  entityId={department.id}
                  entityName={department.name}
                  entityType="department"
                />
                {!department.deletedAt && (
                  <Button
                    type="button"
                    variant={isEditMode ? "secondary" : "outline"}
                    aria-pressed={isEditMode}
                    onClick={toggleEditMode}
                  >
                    {isEditMode ? (
                      <Check aria-hidden="true" />
                    ) : (
                      <Pencil aria-hidden="true" />
                    )}
                    {isEditMode ? "Завершить редактирование" : "Изменить"}
                  </Button>
                )}
                {department.deletedAt ? (
                  <RestoreDepartmentDialog
                    departmentId={department.id}
                    departmentName={department.name}
                  />
                ) : (
                  <DeleteDepartmentDialog
                    departmentId={department.id}
                    departmentName={department.name}
                  />
                )}
              </CardAction>
            </CardHeader>
            <CardContent className="space-y-6">
              <div>
                <div className="mb-2 flex flex-wrap items-center justify-between gap-2">
                  <p className="text-sm font-medium text-muted-foreground">
                    Родительский департамент
                  </p>
                  {isEditMode && (
                    <ChangeDepartmentParentDialog
                      department={department}
                      currentParent={parent}
                    />
                  )}
                </div>
                {department.parentId ? (
                  <Link
                    href={`/departments/${department.parentId}?includeDeleted=${includeDeleted}`}
                    className="mt-1 inline-block text-sm text-primary hover:underline"
                  >
                    {parent?.name ?? department.parentId}
                  </Link>
                ) : (
                  <p className="mt-1 text-sm">Корневой департамент</p>
                )}
              </div>

              <div>
                <div className="mb-3 flex flex-wrap items-center justify-between gap-2">
                  <div className="flex items-center gap-2">
                    <Network
                      aria-hidden="true"
                      className="size-4 text-muted-foreground"
                    />
                    <p className="text-sm font-medium text-muted-foreground">
                      Дочерние департаменты
                    </p>
                  </div>
                  <label className="flex cursor-pointer items-center gap-2 text-sm text-muted-foreground">
                    <input
                      type="checkbox"
                      checked={includeDeleted}
                      onChange={(event) => {
                        setIncludeDeleted(event.target.checked);
                        setExpandedDepartmentIds(new Set());
                      }}
                      className="accent-primary"
                    />
                    Включая удалённые
                  </label>
                </div>
                {children.length > 0 ? (
                  <div>
                    <div className="divide-y">
                      {children.map((child) =>
                        renderDepartmentTree(child, 0),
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
                    Дочерних департаментов нет.
                  </p>
                )}
              </div>

              <div>
                <div className="mb-3 flex flex-wrap items-center gap-2">
                  <Building2
                    aria-hidden="true"
                    className="size-4 text-muted-foreground"
                  />
                  <p className="text-sm font-medium text-muted-foreground">
                    Офисы
                  </p>
                  {isEditMode && (
                    <div className="ml-auto">
                      <ChangeDepartmentLocationsDialog
                        departmentId={department.id}
                        locationIds={locationIds}
                      />
                    </div>
                  )}
                </div>
                {locations.length > 0 ? (
                  <ul className="flex flex-wrap gap-2">
                    {locations.map((location) => (
                      <li key={location.id}>
                        <Link
                          href={`/locations/${location.id}`}
                          aria-label={`Открыть офис ${location.name}`}
                          className="inline-flex rounded-lg border bg-muted/40 px-3 py-2 text-xs text-primary underline decoration-primary/40 underline-offset-2 hover:bg-accent hover:decoration-primary"
                        >
                          {location.name}
                        </Link>
                      </li>
                    ))}
                  </ul>
                ) : locationsError ? (
                  <p role="alert" className="text-sm text-destructive">
                    {locationsError}
                  </p>
                ) : (
                  <p className="text-sm text-muted-foreground">
                    Связанных офисов нет.
                  </p>
                )}
                {locations.length > 0 && locationsError && (
                  <p role="alert" className="mt-2 text-sm text-destructive">
                    {locationsError}
                  </p>
                )}
              </div>

              <div>
                <div className="mb-3 flex flex-wrap items-center gap-2">
                  <BriefcaseBusiness
                    aria-hidden="true"
                    className="size-4 text-muted-foreground"
                  />
                  <p className="text-sm font-medium text-muted-foreground">
                    Руководящая должность
                  </p>
                  {isEditMode && (
                    <div className="ml-auto">
                      <ChangeDepartmentChiefDialog department={department} />
                    </div>
                  )}
                </div>
                {department.chiefPositionId ? (
                  chiefPosition ? (
                    <Link
                      href={`/positions/${chiefPosition.id}`}
                      className="text-sm text-primary hover:underline"
                    >
                      {chiefPosition.name}
                    </Link>
                  ) : chiefPositionError ? (
                    <p role="alert" className="text-sm text-destructive">
                      {chiefPositionError}
                    </p>
                  ) : (
                    <p className="text-sm text-muted-foreground">
                      Загружаем должность…
                    </p>
                  )
                ) : (
                  <p className="text-sm text-muted-foreground">
                    Не назначена.
                  </p>
                )}
              </div>

              <div>
                <div className="mb-3 flex items-center gap-2">
                  <button
                    type="button"
                    disabled={!department.positionsIds?.length}
                    aria-expanded={isPositionsExpanded}
                    aria-controls="department-positions"
                    onClick={() => void togglePositions()}
                    className="flex min-w-0 flex-1 items-center gap-2 text-left disabled:cursor-not-allowed disabled:opacity-50"
                  >
                    <BriefcaseBusiness
                      aria-hidden="true"
                      className="size-4 text-muted-foreground"
                    />
                    <span className="text-sm font-medium text-muted-foreground">
                      Должности ({department.positionsIds?.length ?? 0})
                    </span>
                    {!!department.positionsIds?.length && (
                      <ChevronDown
                        aria-hidden="true"
                        className={`ml-auto size-4 text-muted-foreground transition-transform ${
                          isPositionsExpanded ? "rotate-180" : ""
                        }`}
                      />
                    )}
                  </button>
                  {isEditMode && (
                    <ChangeDepartmentPositionsDialog
                      departmentId={department.id}
                      positionIds={department.positionsIds ?? []}
                      chiefPositionId={department.chiefPositionId}
                    />
                  )}
                </div>
                <div
                  id="department-positions"
                  hidden={!isPositionsExpanded}
                  className="space-y-2"
                >
                  {isPositionsLoading ? (
                    <p className="text-sm text-muted-foreground">
                      Загружаем должности…
                    </p>
                  ) : positions.length > 0 ? (
                    <>
                      <div className="divide-y">
                        {positions.map((position) =>
                          renderPositionTree(position, 0),
                        )}
                      </div>
                      {positionsError && (
                        <p role="alert" className="text-sm text-destructive">
                          {positionsError}
                        </p>
                      )}
                      {positionChildrenError && (
                        <p role="alert" className="text-sm text-destructive">
                          {positionChildrenError}
                        </p>
                      )}
                    </>
                  ) : positionsError ? (
                    <p role="alert" className="text-sm text-destructive">
                      {positionsError}
                    </p>
                  ) : (
                    <p className="text-sm text-muted-foreground">
                      Связанных должностей нет.
                    </p>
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
