"use client";

import { useState } from "react";
import { useRouter } from "next/navigation";
import { AlertDialog } from "@base-ui/react/alert-dialog";
import { RotateCcw } from "lucide-react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { DepartmentsApi } from "@/entities/departments/api";
import { getApiErrorMessage } from "@/shared/api/get-api-error-message";
import { Button } from "@/shared/components/ui/button";

type RestoreDepartmentDialogProps = {
  departmentId: string;
  departmentName: string;
};

export default function RestoreDepartmentDialog({
  departmentId,
  departmentName,
}: RestoreDepartmentDialogProps) {
  const router = useRouter();
  const queryClient = useQueryClient();
  const [open, setOpen] = useState(false);

  const restoreDepartment = useMutation({
    mutationFn: () => DepartmentsApi.restoreDepartment(departmentId),
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ["departments"] }),
        queryClient.invalidateQueries({
          queryKey: ["statistics", "department", departmentId],
        }),
      ]);
      setOpen(false);
      router.refresh();
    },
  });

  const handleOpenChange = (nextOpen: boolean) => {
    if (nextOpen) {
      restoreDepartment.reset();
    }
    if (!restoreDepartment.isPending) {
      setOpen(nextOpen);
    }
  };

  return (
    <AlertDialog.Root open={open} onOpenChange={handleOpenChange}>
      <Button
        type="button"
        variant="outline"
        onClick={() => handleOpenChange(true)}
      >
        <RotateCcw aria-hidden="true" />
        Восстановить
      </Button>
      <AlertDialog.Portal>
        <AlertDialog.Backdrop className="fixed inset-0 z-50 bg-black/50 transition-opacity data-ending-style:opacity-0 data-starting-style:opacity-0" />
        <AlertDialog.Popup className="fixed left-1/2 top-1/2 z-50 w-[calc(100%-2rem)] max-w-md -translate-x-1/2 -translate-y-1/2 rounded-xl border bg-background p-6 text-foreground shadow-lg outline-none">
          <div className="space-y-2">
            <AlertDialog.Title className="text-lg font-semibold">
              Восстановить департамент?
            </AlertDialog.Title>
            <AlertDialog.Description className="text-sm text-muted-foreground">
              Департамент «{departmentName}» снова станет активным. Связи с
              должностями и офисами, удалённые вместе с департаментом, не
              восстанавливаются.
            </AlertDialog.Description>
          </div>

          {restoreDepartment.isError && (
            <p role="alert" className="mt-4 text-sm text-destructive">
              {getApiErrorMessage(
                restoreDepartment.error,
                "Не удалось восстановить департамент.",
              )}
            </p>
          )}

          <div className="mt-6 flex justify-end gap-2">
            <Button
              type="button"
              variant="outline"
              onClick={() => handleOpenChange(false)}
              disabled={restoreDepartment.isPending}
            >
              Отмена
            </Button>
            <Button
              type="button"
              disabled={restoreDepartment.isPending}
              onClick={() => restoreDepartment.mutate()}
            >
              {restoreDepartment.isPending
                ? "Восстанавливаем…"
                : "Восстановить"}
            </Button>
          </div>
        </AlertDialog.Popup>
      </AlertDialog.Portal>
    </AlertDialog.Root>
  );
}
