"use client";

import Link from "next/link";
import { Fragment, useMemo, useState, type FormEvent } from "react";
import {
  useMutation,
  useQueries,
  useQuery,
  useQueryClient,
} from "@tanstack/react-query";
import {
  ArrowLeft,
  BriefcaseBusiness,
  Check,
  ChevronRight,
  Network,
  Pencil,
} from "lucide-react";
import { z } from "zod";
import { PositionsApi } from "@/entities/positions/api";
import type {
  GetPositionMatrixResponse,
  UpdatePositionMatrixDto,
} from "@/entities/positions/types";
import { getApiErrorMessage } from "@/shared/api/get-api-error-message";
import { Button } from "@/shared/components/ui/button";
import { Input } from "@/shared/components/ui/input";
import CreatePositionDialog from "@/features/positions-manage/create-position-dialog";
import EntityStatisticsDialog from "@/features/statistics/entity-statistics-dialog";
import {
  Card,
  CardAction,
  CardContent,
  CardDescription,
  CardHeader,
  CardTitle,
} from "@/shared/components/ui/card";
import DeletePositionDialog from "@/features/positions-manage/delete-position-dialog";
import RestorePositionDialog from "@/features/positions-manage/restore-position-dialog";
import ChangePositionParentDialog from "@/features/positions-manage/change-position-parent-dialog";

const updatePositionSchema = z.object({
  name: z
    .string()
    .trim()
    .transform((value) => value.replace(/\s+/g, " "))
    .pipe(
      z
        .string()
        .min(3, "Название должности должно содержать не менее 3 символов.")
        .max(150, "Название должности не должно превышать 150 символов."),
    ),
  slug: z
    .string()
    .trim()
    .pipe(
      z
        .string()
        .min(1, "Введите slug должности.")
        .regex(
          /^[a-z0-9]{1,150}$/,
          "Slug должен содержать только строчные латинские буквы и цифры (до 150 символов).",
        ),
    ),
});

export default function PositionDetails({
  id,
  initialIncludeDeleted,
}: {
  id: string;
  initialIncludeDeleted: boolean;
}) {
  const queryClient = useQueryClient();
  const [expandedIds, setExpandedIds] = useState<Set<string>>(new Set());
  const [includeDeleted, setIncludeDeleted] = useState(initialIncludeDeleted);
  const [isEditMode, setIsEditMode] = useState(false);
  const [nameDraft, setNameDraft] = useState("");
  const [slugDraft, setSlugDraft] = useState("");
  const [fieldErrors, setFieldErrors] = useState<{
    name?: string;
    slug?: string;
  }>({});

  const positionQuery = useQuery({
    queryKey: ["positions", "details", id],
    queryFn: () => PositionsApi.getById(id),
  });
  const position = positionQuery.data;
  const currentSlug = position?.path.split(".").pop() ?? "";

  const updatePosition = useMutation({
    mutationFn: (updates: UpdatePositionMatrixDto) =>
      PositionsApi.updatePosition(id, updates),
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ["positions"] }),
        queryClient.invalidateQueries({
          queryKey: ["statistics", "position", id],
        }),
      ]);
      setIsEditMode(false);
    },
  });

  const parentQuery = useQuery({
    queryKey: ["positions", "details", position?.parentId],
    queryFn: () => PositionsApi.getById(position!.parentId as string),
    enabled: Boolean(position?.parentId),
  });
  const parent = parentQuery.data ?? null;

  const childrenQuery = useQuery({
    queryKey: ["positions", "children", id, includeDeleted],
    queryFn: () => PositionsApi.getChildren(id, includeDeleted),
  });
  const children = childrenQuery.data ?? [];
  const isLoading =
    positionQuery.isLoading ||
    childrenQuery.isLoading ||
    (Boolean(position?.parentId) && parentQuery.isLoading);
  const error =
    positionQuery.error instanceof Error
      ? positionQuery.error.message
      : childrenQuery.error instanceof Error
        ? childrenQuery.error.message
        : parentQuery.error instanceof Error
          ? parentQuery.error.message
          : null;

  const expandedIdsList = useMemo(() => Array.from(expandedIds), [expandedIds]);
  const childQueries = useQueries({
    queries: expandedIdsList.map((positionId) => ({
      queryKey: ["positions", "children", positionId, includeDeleted],
      queryFn: () => PositionsApi.getChildren(positionId, includeDeleted),
    })),
  });
  const childrenById = useMemo(
    () =>
      expandedIdsList.reduce<Record<string, GetPositionMatrixResponse[]>>(
        (result, positionId, index) => {
          const data = childQueries[index]?.data;
          if (data) {
            result[positionId] = data;
          }
          return result;
        },
        {},
      ),
    [childQueries, expandedIdsList],
  );
  const loadingIds = useMemo(
    () =>
      new Set(
        expandedIdsList.filter((_, index) => childQueries[index]?.isLoading),
      ),
    [childQueries, expandedIdsList],
  );
  const childrenError = childQueries.some((query) => query.isError)
    ? "Не удалось загрузить подчинённые должности"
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

  const toggleEditMode = () => {
    if (!position) {
      return;
    }

    if (isEditMode) {
      setNameDraft(position.name);
      setSlugDraft(currentSlug);
      setFieldErrors({});
      updatePosition.reset();
    } else {
      setNameDraft(position.name);
      setSlugDraft(currentSlug);
      setFieldErrors({});
    }

    setIsEditMode((current) => !current);
  };

  const handleUpdatePosition = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();

    const validation = updatePositionSchema.safeParse({
      name: nameDraft,
      slug: slugDraft,
    });

    if (!validation.success) {
      setFieldErrors({
        name: validation.error.issues.find((issue) => issue.path[0] === "name")
          ?.message,
        slug: validation.error.issues.find((issue) => issue.path[0] === "slug")
          ?.message,
      });
      return;
    }

    setFieldErrors({});
    updatePosition.mutate({
      newName:
        validation.data.name === position?.name ? null : validation.data.name,
      newSlug:
        validation.data.slug === currentSlug ? null : validation.data.slug,
    });
  };

  const hasPositionChanges =
    Boolean(position) &&
    (nameDraft.trim().replace(/\s+/g, " ") !== position?.name ||
      slugDraft.trim() !== currentSlug);

  const renderPositionTree = (
    item: GetPositionMatrixResponse,
    level: number,
  ): React.ReactNode => {
    const expanded = expandedIds.has(item.id);
    const loading = loadingIds.has(item.id);
    const hasChildren = item.childsIds.length > 0;

    return (
      <Fragment key={item.id}>
        <div
          className="flex items-center gap-2 border-b py-2 last:border-b-0"
          style={{ paddingLeft: `${level * 24}px` }}
        >
          <button
            type="button"
            disabled={!hasChildren}
            aria-expanded={expanded}
            aria-label={`${expanded ? "Свернуть" : "Раскрыть"} ${item.name}`}
            onClick={() => void togglePosition(item.id)}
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
            href={`/positions/${item.id}?includeDeleted=${includeDeleted}`}
            className="min-w-0 flex-1 text-sm text-primary hover:underline"
          >
            {item.name}
          </Link>
          <span className="shrink-0 text-xs text-muted-foreground">
            {loading
              ? "Загрузка…"
              : hasChildren
                ? `Подчинённых: ${item.childsIds.length}`
                : ""}
          </span>
        </div>
        {expanded &&
          (childrenById[item.id] ?? []).map((child) =>
            renderPositionTree(child, level + 1),
          )}
      </Fragment>
    );
  };

  return (
    <div className="mx-auto max-w-4xl">
      <Link href="/positions" className="mb-6 inline-flex">
        <Button variant="ghost" size="sm">
          <ArrowLeft aria-hidden="true" />К списку должностей
        </Button>
      </Link>

      {error ? (
        <div
          role="alert"
          className="rounded-xl border border-destructive/30 bg-destructive/5 px-6 py-10 text-center"
        >
          <p className="font-medium text-destructive">{error}</p>
          <p className="mt-2 text-sm text-muted-foreground">
            Проверьте идентификатор должности и доступность backend.
          </p>
        </div>
      ) : isLoading ? (
        <div className="h-72 animate-pulse rounded-xl border bg-muted/40" />
      ) : position ? (
        <>
          <header className="mb-8">
            <p className="text-sm font-medium text-primary">Должность</p>
            {isEditMode ? (
              <form
                onSubmit={handleUpdatePosition}
                className="mt-4 max-w-xl space-y-4"
              >
                <div className="space-y-2">
                  <label
                    htmlFor="position-name"
                    className="text-sm font-medium"
                  >
                    Название
                  </label>
                  <Input
                    id="position-name"
                    value={nameDraft}
                    onChange={(event) => {
                      setNameDraft(event.target.value);
                      setFieldErrors((current) => ({
                        ...current,
                        name: undefined,
                      }));
                      updatePosition.reset();
                    }}
                    aria-invalid={Boolean(fieldErrors.name)}
                    aria-describedby={
                      fieldErrors.name ? "position-name-error" : undefined
                    }
                    disabled={updatePosition.isPending}
                  />
                  {fieldErrors.name && (
                    <p
                      id="position-name-error"
                      role="alert"
                      className="text-sm text-destructive"
                    >
                      {fieldErrors.name}
                    </p>
                  )}
                </div>
                <div className="space-y-2">
                  <label
                    htmlFor="position-slug"
                    className="text-sm font-medium"
                  >
                    Slug
                  </label>
                  <Input
                    id="position-slug"
                    value={slugDraft}
                    onChange={(event) => {
                      setSlugDraft(event.target.value);
                      setFieldErrors((current) => ({
                        ...current,
                        slug: undefined,
                      }));
                      updatePosition.reset();
                    }}
                    autoCapitalize="none"
                    aria-invalid={Boolean(fieldErrors.slug)}
                    aria-describedby={
                      fieldErrors.slug ? "position-slug-error" : undefined
                    }
                    disabled={updatePosition.isPending}
                  />
                  {fieldErrors.slug && (
                    <p
                      id="position-slug-error"
                      role="alert"
                      className="text-sm text-destructive"
                    >
                      {fieldErrors.slug}
                    </p>
                  )}
                </div>
                {updatePosition.isError && (
                  <p role="alert" className="text-sm text-destructive">
                    {getApiErrorMessage(
                      updatePosition.error,
                      "Не удалось изменить должность.",
                      "Должность с таким названием или slug уже существует.",
                    )}
                  </p>
                )}
                <Button
                  type="submit"
                  disabled={updatePosition.isPending || !hasPositionChanges}
                >
                  {updatePosition.isPending
                    ? "Сохраняем…"
                    : "Сохранить название и slug"}
                </Button>
              </form>
            ) : (
              <h1 className="mt-2 text-3xl font-semibold tracking-tight sm:text-4xl">
                {position.name}
              </h1>
            )}
            <p className="mt-3 text-sm text-muted-foreground">
              Путь в иерархии: {position.path}
            </p>
          </header>

          <Card>
            <CardHeader className="grid-cols-[1fr_auto] items-center">
              <div className="flex min-w-0 items-center gap-3">
                <span
                  className={`flex size-12 shrink-0 items-center justify-center rounded-xl ${
                    position.deletedAt
                      ? "bg-muted/50 text-muted-foreground/60"
                      : "bg-primary/10 text-primary"
                  }`}
                >
                  <BriefcaseBusiness aria-hidden="true" className="size-6" />
                </span>
                <div className="min-w-0 space-y-1">
                  <CardTitle>Информация о должности</CardTitle>
                  <CardDescription>
                    Идентификатор: {position.id}
                  </CardDescription>
                </div>
              </div>
              <CardAction className="row-span-1 flex flex-wrap items-center justify-end gap-2 self-center">
                <EntityStatisticsDialog
                  entityId={position.id}
                  entityName={position.name}
                  entityType="position"
                />
                {!position.deletedAt && (
                  <Button
                    type="button"
                    variant={isEditMode ? "secondary" : "outline"}
                    aria-pressed={isEditMode}
                    onClick={toggleEditMode}
                    disabled={updatePosition.isPending}
                  >
                    {isEditMode ? (
                      <Check aria-hidden="true" />
                    ) : (
                      <Pencil aria-hidden="true" />
                    )}
                    {isEditMode ? "Завершить редактирование" : "Изменить"}
                  </Button>
                )}
                {position.deletedAt ? (
                  <RestorePositionDialog
                    positionId={position.id}
                    positionName={position.name}
                  />
                ) : (
                  <DeletePositionDialog
                    positionId={position.id}
                    positionName={position.name}
                  />
                )}
              </CardAction>
            </CardHeader>
            <CardContent className="space-y-6">
              <div>
                <div className="mb-2 flex flex-wrap items-center justify-between gap-2">
                  <p className="text-sm font-medium text-muted-foreground">
                    Родительская должность
                  </p>
                  {isEditMode && !position.deletedAt && (
                    <ChangePositionParentDialog
                      position={position}
                      currentParent={parent}
                    />
                  )}
                </div>
                {position.parentId ? (
                  <Link
                    href={`/positions/${position.parentId}?includeDeleted=${includeDeleted}`}
                    className="mt-1 inline-block text-sm text-primary hover:underline"
                  >
                    {parent?.name ?? position.parentId}
                  </Link>
                ) : (
                  <p className="mt-1 text-sm">Корневая должность</p>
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
                      Подчинённые должности
                    </p>
                  </div>
                  <label className="flex cursor-pointer items-center gap-2 text-sm text-muted-foreground">
                    <input
                      type="checkbox"
                      checked={includeDeleted}
                      onChange={(event) => {
                        setIncludeDeleted(event.target.checked)
                        setExpandedIds(new Set())
                      }}
                      className="accent-primary"
                    />
                    Включая удалённые
                  </label>
                  <CreatePositionDialog parentPosition={position} />
                </div>
                {children.length > 0 ? (
                  <div>
                    <div className="divide-y">
                      {children.map((child) => renderPositionTree(child, 0))}
                    </div>
                    {childrenError && (
                      <p role="alert" className="mt-2 text-sm text-destructive">
                        {childrenError}
                      </p>
                    )}
                  </div>
                ) : (
                  <p className="text-sm text-muted-foreground">
                    Подчинённых должностей нет.
                  </p>
                )}
              </div>
            </CardContent>
          </Card>
        </>
      ) : null}
    </div>
  );
}
