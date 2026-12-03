"use client";

import { useState } from "react";
import { Dialog } from "@base-ui/react/dialog";
import { GitBranch, X } from "lucide-react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import type { GetPositionMatrixResponse } from "@/entities/positions/types";
import { PositionsApi } from "@/entities/positions/api";
import { getApiErrorMessage } from "@/shared/api/get-api-error-message";
import { Button } from "@/shared/components/ui/button";
import PositionHierarchyPicker from "./position-hierarchy-picker";

type ChangePositionParentDialogProps = {
  position: GetPositionMatrixResponse;
  currentParent: GetPositionMatrixResponse | null;
};

export default function ChangePositionParentDialog({
  position,
  currentParent,
}: ChangePositionParentDialogProps) {
  const queryClient = useQueryClient();
  const [open, setOpen] = useState(false);
  const [showHierarchy, setShowHierarchy] = useState(false);
  const [parentId, setParentId] = useState<string | null>(position.parentId);

  const positionsQuery = useQuery({
    queryKey: ["positions", "parent-options"],
    queryFn: PositionsApi.getAll,
    enabled: open,
  });
  const availablePositions =
    positionsQuery.data?.filter(
      (candidate) =>
        candidate.id !== position.id &&
        !candidate.path.startsWith(`${position.path}.`),
    ) ?? [];

  const changeParent = useMutation({
    mutationFn: () => PositionsApi.changeParent(position.id, { parentId }),
    onSuccess: async () => {
      const affectedPositionIds = [
        position.id,
        position.parentId,
        parentId,
      ].filter((id): id is string => id !== null);
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ["positions"] }),
        ...affectedPositionIds.map((id) =>
          queryClient.invalidateQueries({
            queryKey: ["statistics", "position", id],
          }),
        ),
      ]);
      setOpen(false);
    },
  });

  const handleOpenChange = (nextOpen: boolean) => {
    if (nextOpen) {
      changeParent.reset();
      setParentId(position.parentId);
      setShowHierarchy(false);
    }
    setOpen(nextOpen);
  };

  const optionsError = positionsQuery.error;

  return (
    <Dialog.Root open={open} onOpenChange={handleOpenChange}>
      <Button
        type="button"
        variant="outline"
        onClick={() => handleOpenChange(true)}
      >
        <GitBranch aria-hidden="true" />
        Изменить родительскую должность
      </Button>
      <Dialog.Portal>
        <Dialog.Backdrop className="fixed inset-0 z-50 bg-black/50 transition-opacity data-ending-style:opacity-0 data-starting-style:opacity-0" />
        <Dialog.Popup className="fixed left-1/2 top-1/2 z-50 max-h-[calc(100vh-2rem)] w-[calc(100%-2rem)] max-w-lg -translate-x-1/2 -translate-y-1/2 overflow-y-auto rounded-xl border bg-background p-6 text-foreground shadow-lg outline-none">
          <div className="mb-6 flex items-start justify-between gap-4">
            <div>
              <Dialog.Title className="text-lg font-semibold">
                Изменить родительскую должность
              </Dialog.Title>
              <Dialog.Description className="mt-1 text-sm text-muted-foreground">
                Выберите нового родителя в иерархии или переместите должность в
                корень.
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
            <p className="text-sm">
              Текущий родитель:{" "}
              <span className="font-medium">
                {currentParent?.name ?? "Корневая должность"}
              </span>
            </p>
            <Button
              type="button"
              variant="outline"
              onClick={() => setShowHierarchy((current) => !current)}
              disabled={changeParent.isPending}
            >
              <GitBranch aria-hidden="true" />
              {showHierarchy ? "Скрыть иерархию" : "Выбрать в иерархии"}
            </Button>
            {positionsQuery.isLoading && (
              <p role="status" className="text-xs text-muted-foreground">
                Загружаем должности…
              </p>
            )}
            {optionsError && (
              <p role="alert" className="text-sm text-destructive">
                {getApiErrorMessage(
                  optionsError,
                  "Не удалось загрузить список родительских должностей.",
                )}
              </p>
            )}

            {showHierarchy && (
              <PositionHierarchyPicker
                inputId="change-position-parent"
                positions={availablePositions}
                selectedId={parentId}
                onSelect={(nextParentId) => {
                  setParentId(nextParentId);
                  changeParent.reset();
                }}
              />
            )}

            {changeParent.isError && (
              <p role="alert" className="text-sm text-destructive">
                {getApiErrorMessage(
                  changeParent.error,
                  "Не удалось изменить родительскую должность.",
                )}
              </p>
            )}

            <div className="flex justify-end gap-2 pt-2">
              <Button
                type="button"
                variant="outline"
                onClick={() => handleOpenChange(false)}
                disabled={changeParent.isPending}
              >
                Отмена
              </Button>
              <Button
                type="button"
                onClick={() => changeParent.mutate()}
                disabled={
                  changeParent.isPending ||
                  positionsQuery.isLoading ||
                  Boolean(optionsError) ||
                  parentId === position.parentId
                }
              >
                {changeParent.isPending ? "Сохраняем…" : "Сохранить"}
              </Button>
            </div>
          </div>
        </Dialog.Popup>
      </Dialog.Portal>
    </Dialog.Root>
  );
}
