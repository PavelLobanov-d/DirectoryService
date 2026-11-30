"use client";

import { useMemo, useState, type ReactNode } from "react";
import { Dialog } from "@base-ui/react/dialog";
import { BriefcaseBusiness, ChevronRight, X } from "lucide-react";
import {
  useMutation,
  useQueries,
  useQuery,
  useQueryClient,
} from "@tanstack/react-query";
import { DepartmentsApi } from "@/entities/departments/api";
import { PositionsApi } from "@/entities/positions/api";
import type { GetPositionMatrixResponse } from "@/entities/positions/types";
import { getApiErrorMessage } from "@/shared/api/get-api-error-message";
import { Button } from "@/shared/components/ui/button";
import { Input } from "@/shared/components/ui/input";

type ChangeDepartmentPositionsDialogProps = {
  departmentId: string;
  positionIds: string[];
  chiefPositionId: string | null;
};

export default function ChangeDepartmentPositionsDialog({
  departmentId,
  positionIds,
  chiefPositionId,
}: ChangeDepartmentPositionsDialogProps) {
  const queryClient = useQueryClient();
  const [open, setOpen] = useState(false);
  const [search, setSearch] = useState("");
  const [selectedPositionIds, setSelectedPositionIds] =
    useState<string[]>(positionIds);
  const [expandedPositionIds, setExpandedPositionIds] = useState<Set<string>>(
    new Set(),
  );

  const possiblePositionsQuery = useQuery({
    queryKey: ["positions", "children", chiefPositionId],
    queryFn: () => {
      if (!chiefPositionId) {
        throw new Error("У департамента не назначена руководящая должность.");
      }

      return PositionsApi.getChildren(chiefPositionId);
    },
    enabled: open && Boolean(chiefPositionId),
  });
  const expandedPositionIdsList = useMemo(
    () => Array.from(expandedPositionIds),
    [expandedPositionIds],
  );
  const positionChildrenQueries = useQueries({
    queries: expandedPositionIdsList.map((positionId) => ({
      queryKey: ["positions", "children", positionId],
      queryFn: () => PositionsApi.getChildren(positionId),
      enabled: open,
    })),
  });
  const childrenById = useMemo(
    () =>
      expandedPositionIdsList.reduce<
        Record<string, GetPositionMatrixResponse[]>
      >((result, positionId, index) => {
        const children = positionChildrenQueries[index]?.data;
        if (children) {
          result[positionId] = children;
        }
        return result;
      }, {}),
    [expandedPositionIdsList, positionChildrenQueries],
  );
  const loadingPositionIds = useMemo(
    () =>
      new Set(
        expandedPositionIdsList.filter(
          (_, index) => positionChildrenQueries[index]?.isLoading,
        ),
      ),
    [expandedPositionIdsList, positionChildrenQueries],
  );
  const positionChildrenError = positionChildrenQueries.find(
    (query) => query.error,
  )?.error;
  const rootPositions = possiblePositionsQuery.data ?? [];
  const positionsInLoadedTree = new Set(
    rootPositions.map((position) => position.id),
  );
  expandedPositionIdsList.forEach((positionId) => {
    (childrenById[positionId] ?? []).forEach((position) => {
      positionsInLoadedTree.add(position.id);
    });
  });
  const canLoadCurrentPositions =
    !chiefPositionId || possiblePositionsQuery.data !== undefined;
  const positionsToLoad = canLoadCurrentPositions
    ? positionIds.filter((positionId) => !positionsInLoadedTree.has(positionId))
    : [];
  const currentPositionQueries = useQueries({
    queries: positionsToLoad.map((positionId) => ({
      queryKey: ["positions", "details", positionId],
      queryFn: () => PositionsApi.getById(positionId),
      enabled: open,
    })),
  });
  const currentPositions = currentPositionQueries.flatMap((query) =>
    query.data ? [query.data] : [],
  );

  const updatePositions = useMutation({
    mutationFn: async (nextPositionIds: string[]) => {
      const currentIds = new Set(positionIds);
      const nextIds = new Set(nextPositionIds);
      const additions = nextPositionIds.filter((id) => !currentIds.has(id));
      const removals = positionIds.filter((id) => !nextIds.has(id));
      const results = await Promise.allSettled([
        ...additions.map((id) =>
          DepartmentsApi.linkPosition(departmentId, id),
        ),
        ...removals.map((id) =>
          DepartmentsApi.detachPosition(departmentId, id),
        ),
      ]);
      const errors = results
        .filter((result) => result.status === "rejected")
        .map((result) =>
          result.status === "rejected"
            ? getApiErrorMessage(
                result.reason,
                "Не удалось изменить привязку должности.",
              )
            : "",
        );

      if (errors.length > 0) {
        throw new Error(
          `Не удалось применить все изменения должностей: ${errors.join("; ")}`,
        );
      }
    },
    onSuccess: async () => {
      await queryClient.invalidateQueries({
        queryKey: ["departments", "details", departmentId],
      });
      setOpen(false);
    },
    onError: async () => {
      await queryClient.invalidateQueries({
        queryKey: ["departments", "details", departmentId],
      });
    },
  });

  const handleOpenChange = (nextOpen: boolean) => {
    if (nextOpen) {
      updatePositions.reset();
      setSelectedPositionIds(positionIds);
      setSearch("");
      setExpandedPositionIds(new Set());
    }
    setOpen(nextOpen);
  };

  const currentPositionsError = currentPositionQueries.find(
    (query) => query.error,
  )?.error;
  const optionsError = possiblePositionsQuery.error
    ? getApiErrorMessage(
        possiblePositionsQuery.error,
        "Не удалось загрузить доступные должности.",
      )
    : positionChildrenError
      ? getApiErrorMessage(
          positionChildrenError,
          "Не удалось загрузить дочерние должности.",
        )
    : currentPositionsError
      ? getApiErrorMessage(
          currentPositionsError,
          "Не удалось загрузить уже связанные должности.",
        )
    : null;
  const normalizedSearch = search.trim().toLocaleLowerCase();
  const matchesSearch = (position: GetPositionMatrixResponse) =>
    !normalizedSearch ||
    position.name.toLocaleLowerCase().includes(normalizedSearch) ||
    position.path.toLocaleLowerCase().includes(normalizedSearch);
  const hasMatchingDescendant = (
    position: GetPositionMatrixResponse,
  ): boolean =>
    (childrenById[position.id] ?? []).some(
      (child) => matchesSearch(child) || hasMatchingDescendant(child),
    );
  const shouldShowPosition = (position: GetPositionMatrixResponse) =>
    matchesSearch(position) ||
    hasMatchingDescendant(position) ||
    Boolean(normalizedSearch && position.childsIds.length > 0);
  const currentPositionsToShow = currentPositions.filter(
    (position) =>
      !positionsInLoadedTree.has(position.id) &&
      selectedPositionIds.includes(position.id) &&
      matchesSearch(position),
  );
  const visibleRootPositions = rootPositions.filter(
    shouldShowPosition,
  );
  const positionsLoading =
    possiblePositionsQuery.isLoading ||
    positionChildrenQueries.some((query) => query.isLoading) ||
    currentPositionQueries.some((query) => query.isLoading);
  const changed =
    selectedPositionIds.length !== positionIds.length ||
    selectedPositionIds.some((id) => !positionIds.includes(id));

  const togglePosition = (positionId: string) => {
    setExpandedPositionIds((current) => {
      const next = new Set(current);
      if (next.has(positionId)) {
        next.delete(positionId);
      } else {
        next.add(positionId);
      }
      return next;
    });
  };

  const toggleSelectedPosition = (positionId: string, selected: boolean) => {
    setSelectedPositionIds((current) =>
      selected
        ? current.includes(positionId)
          ? current
          : [...current, positionId]
        : current.filter((id) => id !== positionId),
    );
    updatePositions.reset();
  };

  const renderPositionTree = (
    position: GetPositionMatrixResponse,
    level: number,
  ): ReactNode => {
    const children = childrenById[position.id] ?? [];
    const visibleChildren = children.filter(shouldShowPosition);
    const isExpanded =
      expandedPositionIds.has(position.id) ||
      Boolean(normalizedSearch && hasMatchingDescendant(position));
    const hasChildren = position.childsIds.length > 0;
    const isSelected = selectedPositionIds.includes(position.id);
    const isLoadingChildren = loadingPositionIds.has(position.id);

    return (
      <div
        key={position.id}
        role="treeitem"
        aria-expanded={hasChildren ? isExpanded : undefined}
        aria-selected={isSelected}
      >
        <div
          className="flex items-center gap-2 border-b py-2 last:border-b-0"
          style={{ paddingLeft: `${level * 24}px` }}
        >
          <button
            type="button"
            disabled={!hasChildren}
            onClick={() => togglePosition(position.id)}
            aria-expanded={isExpanded}
            aria-label={`${isExpanded ? "Свернуть" : "Раскрыть"} ${position.name}`}
            className="rounded p-1 text-muted-foreground hover:bg-accent disabled:invisible"
          >
            <ChevronRight
              aria-hidden="true"
              className={`size-4 transition-transform ${
                isExpanded ? "rotate-90" : ""
              }`}
            />
          </button>
          <label className="flex min-w-0 flex-1 cursor-pointer items-start gap-3 rounded-md p-2 hover:bg-muted/60">
            <input
              type="checkbox"
              checked={isSelected}
              disabled={updatePositions.isPending}
              onChange={(event) =>
                toggleSelectedPosition(position.id, event.target.checked)
              }
              className="mt-1 accent-primary"
            />
            <span className="min-w-0">
              <span className="block text-sm font-medium">{position.name}</span>
              <span className="block text-xs text-muted-foreground">
                {position.path}
              </span>
            </span>
          </label>
        </div>
        {isExpanded && hasChildren && (
          <div role="group">
            {isLoadingChildren ? (
              <p
                role="status"
                className="py-2 text-sm text-muted-foreground"
                style={{ paddingLeft: `${(level + 1) * 24 + 32}px` }}
              >
                Загружаем дочерние должности…
              </p>
            ) : (
              visibleChildren.map((child) =>
                renderPositionTree(child, level + 1),
              )
            )}
          </div>
        )}
      </div>
    );
  };

  return (
    <Dialog.Root open={open} onOpenChange={handleOpenChange}>
      <Button
        type="button"
        variant="outline"
        onClick={() => handleOpenChange(true)}
      >
        <BriefcaseBusiness aria-hidden="true" />
        Изменить состав
      </Button>
      <Dialog.Portal>
        <Dialog.Backdrop className="fixed inset-0 z-50 bg-black/50 transition-opacity data-ending-style:opacity-0 data-starting-style:opacity-0" />
        <Dialog.Popup className="fixed left-1/2 top-1/2 z-50 max-h-[calc(100vh-2rem)] w-[calc(100%-2rem)] max-w-lg -translate-x-1/2 -translate-y-1/2 overflow-y-auto rounded-xl border bg-background p-6 text-foreground shadow-lg outline-none">
          <div className="mb-6 flex items-start justify-between gap-4">
            <div>
              <Dialog.Title className="text-lg font-semibold">
                Изменить состав должностей
              </Dialog.Title>
              <Dialog.Description className="mt-1 text-sm text-muted-foreground">
                Доступны должности, подчинённые руководящей должности
                департамента.
              </Dialog.Description>
            </div>
            <Dialog.Close
              aria-label="Закрыть"
              className="rounded-md p-1 text-muted-foreground hover:bg-muted"
            >
              <X aria-hidden="true" className="size-4" />
            </Dialog.Close>
          </div>

          <div className="space-y-4">
            {positionsLoading && (
              <p role="status" className="text-sm text-muted-foreground">
                Загружаем должности…
              </p>
            )}
            {optionsError && (
              <p role="alert" className="text-sm text-destructive">
                {optionsError}
              </p>
            )}
            {!positionsLoading &&
              !optionsError &&
              !chiefPositionId && (
                <p className="text-sm text-muted-foreground">
                  Сначала назначьте руководящую должность, чтобы добавить
                  должности.
                </p>
              )}
            {!positionsLoading &&
              !optionsError &&
              chiefPositionId &&
              possiblePositionsQuery.data?.length === 0 && (
                <p className="text-sm text-muted-foreground">
                  Для руководящей должности нет доступных подчинённых
                  должностей.
                </p>
              )}
            {!positionsLoading && !optionsError && (
              <>
                <Input
                  type="search"
                  aria-label="Поиск должностей"
                  placeholder="Поиск по названию или пути"
                  value={search}
                  onChange={(event) => setSearch(event.target.value)}
                  disabled={updatePositions.isPending}
                />
                {visibleRootPositions.length > 0 ? (
                  <div
                    role="tree"
                    aria-label="Доступные должности"
                    aria-multiselectable={true}
                    className="max-h-72 overflow-y-auto rounded-md border p-3"
                  >
                    {visibleRootPositions.map((position) =>
                      renderPositionTree(position, 0),
                    )}
                  </div>
                ) : (
                  <p className="text-sm text-muted-foreground">
                    {normalizedSearch
                      ? "В раскрытых ветках должности не найдены. Раскройте ветку, чтобы загрузить её подчинённые должности."
                      : "Доступные должности не найдены."}
                  </p>
                )}
                {currentPositionsToShow.length > 0 && (
                  <section className="space-y-2">
                    <div>
                      <p className="text-sm font-medium">
                        Уже связанные должности
                      </p>
                      <p className="text-xs text-muted-foreground">
                        Должности из нераскрытых веток можно снять здесь.
                      </p>
                    </div>
                    <div className="max-h-40 space-y-2 overflow-y-auto rounded-md border p-3">
                      {currentPositionsToShow.map((position) => (
                        <label
                          key={position.id}
                          className="flex cursor-pointer items-start gap-3 rounded-md p-2 hover:bg-muted/60"
                        >
                          <input
                            type="checkbox"
                            checked={selectedPositionIds.includes(position.id)}
                            disabled={updatePositions.isPending}
                            onChange={(event) =>
                              toggleSelectedPosition(
                                position.id,
                                event.target.checked,
                              )
                            }
                            className="mt-1 accent-primary"
                          />
                          <span className="min-w-0">
                            <span className="block text-sm font-medium">
                              {position.name}
                            </span>
                            <span className="block text-xs text-muted-foreground">
                              {position.path}
                            </span>
                          </span>
                        </label>
                      ))}
                    </div>
                  </section>
                )}
              </>
            )}
            {updatePositions.isError && (
              <p role="alert" className="text-sm text-destructive">
                {getApiErrorMessage(
                  updatePositions.error,
                  "Не удалось изменить состав должностей.",
                )}
              </p>
            )}

            <div className="flex justify-end gap-2 pt-2">
              <Button
                type="button"
                variant="outline"
                onClick={() => setOpen(false)}
                disabled={updatePositions.isPending}
              >
                Отмена
              </Button>
              <Button
                type="button"
                onClick={() => updatePositions.mutate(selectedPositionIds)}
                disabled={
                  updatePositions.isPending ||
                  positionsLoading ||
                  Boolean(optionsError) ||
                  !changed
                }
              >
                {updatePositions.isPending ? "Сохраняем…" : "Сохранить"}
              </Button>
            </div>
          </div>
        </Dialog.Popup>
      </Dialog.Portal>
    </Dialog.Root>
  );
}
