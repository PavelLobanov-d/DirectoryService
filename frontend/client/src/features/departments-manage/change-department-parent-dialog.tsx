"use client";

import { useState } from "react";
import { Dialog } from "@base-ui/react/dialog";
import { GitBranch, X } from "lucide-react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import type { DepartmentAncestorResponse, GetDepartmentResponse } from "@/entities/departments/types";
import { DepartmentsApi } from "@/entities/departments/api";
import { getApiErrorMessage } from "@/shared/api/get-api-error-message";
import { Button } from "@/shared/components/ui/button";
import DepartmentHierarchyPicker from "./department-hierarchy-picker";

type ChangeDepartmentParentDialogProps = {
  department: GetDepartmentResponse;
  currentParent: DepartmentAncestorResponse | null;
};

export default function ChangeDepartmentParentDialog({
  department,
  currentParent,
}: ChangeDepartmentParentDialogProps) {
  const queryClient = useQueryClient();
  const [open, setOpen] = useState(false);
  const [showHierarchy, setShowHierarchy] = useState(false);
  const [parentId, setParentId] = useState<string | null>(department.parentId);
  const [parentLabel, setParentLabel] = useState(
    currentParent?.name ?? "Корневой департамент",
  );

  const changeParent = useMutation({
    mutationFn: () =>
      DepartmentsApi.changeParent(department.id, { parentId }),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ["departments"] });
      setOpen(false);
    },
  });

  const handleOpenChange = (nextOpen: boolean) => {
    if (nextOpen) {
      changeParent.reset();
      setParentId(department.parentId);
      setParentLabel(currentParent?.name ?? "Корневой департамент");
      setShowHierarchy(false);
    }
    setOpen(nextOpen);
  };

  return (
    <Dialog.Root open={open} onOpenChange={handleOpenChange}>
      <Button
        type="button"
        variant="outline"
        onClick={() => handleOpenChange(true)}
      >
        <GitBranch aria-hidden="true" />
        Изменить родителя
      </Button>
      <Dialog.Portal>
        <Dialog.Backdrop className="fixed inset-0 z-50 bg-black/50 transition-opacity data-ending-style:opacity-0 data-starting-style:opacity-0" />
        <Dialog.Popup className="fixed left-1/2 top-1/2 z-50 max-h-[calc(100vh-2rem)] w-[calc(100%-2rem)] max-w-lg -translate-x-1/2 -translate-y-1/2 overflow-y-auto rounded-xl border bg-background p-6 text-foreground shadow-lg outline-none">
          <div className="mb-6 flex items-start justify-between gap-4">
            <div>
              <Dialog.Title className="text-lg font-semibold">
                Изменить родительский департамент
              </Dialog.Title>
              <Dialog.Description className="mt-1 text-sm text-muted-foreground">
                Выберите нового родителя в иерархии или переместите департамент
                в корень.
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
              Новый родитель: <span className="font-medium">{parentLabel}</span>
            </p>
            <div className="flex flex-col gap-2 sm:flex-row">
              <Button
                type="button"
                variant="outline"
                onClick={() => setShowHierarchy((current) => !current)}
                disabled={changeParent.isPending}
              >
                <GitBranch aria-hidden="true" />
                {showHierarchy ? "Скрыть иерархию" : "Выбрать в иерархии"}
              </Button>
              <Button
                type="button"
                variant="outline"
                onClick={() => {
                  setParentId(null);
                  setParentLabel("Корневой департамент");
                  setShowHierarchy(false);
                  changeParent.reset();
                }}
                disabled={changeParent.isPending || parentId === null}
              >
                Сделать корневым
              </Button>
            </div>

            {showHierarchy && (
              <DepartmentHierarchyPicker
                excludedDepartmentIds={[department.id]}
                excludedPath={department.path}
                onSelect={(parent) => {
                  setParentId(parent.id);
                  setParentLabel(parent.label);
                  setShowHierarchy(false);
                  changeParent.reset();
                }}
              />
            )}

            {changeParent.isError && (
              <p role="alert" className="text-sm text-destructive">
                {getApiErrorMessage(
                  changeParent.error,
                  "Не удалось изменить родительский департамент.",
                )}
              </p>
            )}

            <div className="flex justify-end gap-2 pt-2">
              <Button
                type="button"
                variant="outline"
                onClick={() => setOpen(false)}
                disabled={changeParent.isPending}
              >
                Отмена
              </Button>
              <Button
                type="button"
                onClick={() => changeParent.mutate()}
                disabled={
                  changeParent.isPending || parentId === department.parentId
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
