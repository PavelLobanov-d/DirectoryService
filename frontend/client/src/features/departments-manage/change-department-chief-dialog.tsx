"use client";

import { useState } from "react";
import { Dialog } from "@base-ui/react/dialog";
import { BriefcaseBusiness, X } from "lucide-react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { DepartmentsApi } from "@/entities/departments/api";
import type { GetDepartmentResponse } from "@/entities/departments/types";
import { PositionsApi } from "@/entities/positions/api";
import { getApiErrorMessage } from "@/shared/api/get-api-error-message";
import { Button } from "@/shared/components/ui/button";

type ChangeDepartmentChiefDialogProps = {
  department: GetDepartmentResponse;
};

export default function ChangeDepartmentChiefDialog({
  department,
}: ChangeDepartmentChiefDialogProps) {
  const queryClient = useQueryClient();
  const [open, setOpen] = useState(false);
  const [positionId, setPositionId] = useState(
    department.chiefPositionId ?? "",
  );

  const positionsQuery = useQuery({
    queryKey: ["positions", "all"],
    queryFn: PositionsApi.getAll,
    enabled: open,
  });
  const parentDepartmentQuery = useQuery({
    queryKey: ["departments", "details", department.parentId],
    queryFn: () => {
      if (!department.parentId) {
        throw new Error("У корневого департамента нет родителя.");
      }

      return DepartmentsApi.getById(department.parentId);
    },
    enabled: open && Boolean(department.parentId),
  });

  const parentChiefPositionId =
    parentDepartmentQuery.data?.chiefPositionId ?? null;
  const availablePositions =
    positionsQuery.data?.filter((position) =>
      department.parentId
        ? Boolean(parentChiefPositionId) &&
          position.parentId === parentChiefPositionId
        : position.parentId === null,
    ) ?? [];

  const changeChief = useMutation({
    mutationFn: () =>
      DepartmentsApi.changeChiefPosition(department.id, positionId),
    onSuccess: async () => {
      await queryClient.invalidateQueries({
        queryKey: ["departments", "details", department.id],
      });
      setOpen(false);
    },
  });

  const handleOpenChange = (nextOpen: boolean) => {
    if (nextOpen) {
      changeChief.reset();
      setPositionId(department.chiefPositionId ?? "");
    }
    setOpen(nextOpen);
  };

  const optionsError = positionsQuery.error ?? parentDepartmentQuery.error;
  const optionsLoading =
    positionsQuery.isLoading || parentDepartmentQuery.isLoading;

  return (
    <Dialog.Root open={open} onOpenChange={handleOpenChange}>
      <Button
        type="button"
        variant="outline"
        onClick={() => handleOpenChange(true)}
      >
        <BriefcaseBusiness aria-hidden="true" />
        Изменить руководителя
      </Button>
      <Dialog.Portal>
        <Dialog.Backdrop className="fixed inset-0 z-50 bg-black/50 transition-opacity data-ending-style:opacity-0 data-starting-style:opacity-0" />
        <Dialog.Popup className="fixed left-1/2 top-1/2 z-50 w-[calc(100%-2rem)] max-w-lg -translate-x-1/2 -translate-y-1/2 rounded-xl border bg-background p-6 text-foreground shadow-lg outline-none">
          <div className="mb-6 flex items-start justify-between gap-4">
            <div>
              <Dialog.Title className="text-lg font-semibold">
                Изменить руководителя
              </Dialog.Title>
              <Dialog.Description className="mt-1 text-sm text-muted-foreground">
                Доступны должности, соответствующие уровню департамента.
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
            {optionsLoading && (
              <p role="status" className="text-sm text-muted-foreground">
                Загружаем должности…
              </p>
            )}
            {optionsError && (
              <p role="alert" className="text-sm text-destructive">
                {getApiErrorMessage(
                  optionsError,
                  "Не удалось загрузить должности.",
                )}
              </p>
            )}
            <div className="space-y-2">
              <label
                htmlFor="department-chief-position-change"
                className="text-sm font-medium"
              >
                Должность руководителя
              </label>
              <select
                id="department-chief-position-change"
                value={positionId}
                onChange={(event) => {
                  setPositionId(event.target.value);
                  changeChief.reset();
                }}
                disabled={
                  optionsLoading ||
                  Boolean(optionsError) ||
                  availablePositions.length === 0 ||
                  changeChief.isPending
                }
                className="w-full rounded-md border border-input bg-background px-3 py-2 text-sm"
              >
                <option value="">Выберите должность</option>
                {availablePositions.map((position) => (
                  <option key={position.id} value={position.id}>
                    {position.path} — {position.name}
                  </option>
                ))}
              </select>
              {!optionsLoading &&
                !optionsError &&
                availablePositions.length === 0 && (
                  <p className="text-sm text-muted-foreground">
                    Для этого департамента нет подходящих должностей.
                  </p>
                )}
            </div>

            {changeChief.isError && (
              <p role="alert" className="text-sm text-destructive">
                {getApiErrorMessage(
                  changeChief.error,
                  "Не удалось изменить руководителя.",
                )}
              </p>
            )}

            <div className="flex justify-end gap-2 pt-2">
              <Button
                type="button"
                variant="outline"
                onClick={() => setOpen(false)}
                disabled={changeChief.isPending}
              >
                Отмена
              </Button>
              <Button
                type="button"
                onClick={() => changeChief.mutate()}
                disabled={
                  changeChief.isPending ||
                  optionsLoading ||
                  Boolean(optionsError) ||
                  !positionId ||
                  positionId === department.chiefPositionId
                }
              >
                {changeChief.isPending ? "Сохраняем…" : "Сохранить"}
              </Button>
            </div>
          </div>
        </Dialog.Popup>
      </Dialog.Portal>
    </Dialog.Root>
  );
}
