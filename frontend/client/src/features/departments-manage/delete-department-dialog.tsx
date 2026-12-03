"use client";

import { useState } from "react";
import { useRouter } from "next/navigation";
import { AlertDialog } from "@base-ui/react/alert-dialog";
import { Trash2 } from "lucide-react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { DepartmentsApi } from "@/entities/departments/api";
import { getApiErrorMessage } from "@/shared/api/get-api-error-message";
import { Button } from "@/shared/components/ui/button";

type DeleteDepartmentDialogProps = {
  departmentId: string;
  departmentName: string;
};

export default function DeleteDepartmentDialog({
  departmentId,
  departmentName,
}: DeleteDepartmentDialogProps) {
  const router = useRouter();
  const queryClient = useQueryClient();
  const [open, setOpen] = useState(false);

  const deleteDepartment = useMutation({
    mutationFn: () => DepartmentsApi.deleteDepartment(departmentId),
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ["departments"] }),
        queryClient.invalidateQueries({
          queryKey: ["statistics", "department", departmentId],
        }),
      ]);
      queryClient.removeQueries({
        queryKey: ["departments", "details", departmentId],
      });
      setOpen(false);
      router.push("/departments");
    },
  });

  const handleOpenChange = (nextOpen: boolean) => {
    if (nextOpen) {
      deleteDepartment.reset();
    }
    if (!deleteDepartment.isPending) {
      setOpen(nextOpen);
    }
  };

  return (
    <AlertDialog.Root open={open} onOpenChange={handleOpenChange}>
      <Button
        type="button"
        variant="outline"
        className="border-destructive/30 text-destructive hover:bg-destructive/5 hover:text-destructive"
        onClick={() => handleOpenChange(true)}
      >
        <Trash2 aria-hidden="true" />
        Удалить
      </Button>
      <AlertDialog.Portal>
        <AlertDialog.Backdrop className="fixed inset-0 z-50 bg-black/50 transition-opacity data-ending-style:opacity-0 data-starting-style:opacity-0" />
        <AlertDialog.Popup className="fixed left-1/2 top-1/2 z-50 w-[calc(100%-2rem)] max-w-md -translate-x-1/2 -translate-y-1/2 rounded-xl border bg-background p-6 text-foreground shadow-lg outline-none">
          <div className="space-y-2">
            <AlertDialog.Title className="text-lg font-semibold">
              Удалить департамент?
            </AlertDialog.Title>
            <AlertDialog.Description className="text-sm text-muted-foreground">
              Департамент «{departmentName}» будет удалён вместе со связями.
              Департаменты с дочерними подразделениями удалить нельзя.
            </AlertDialog.Description>
          </div>

          {deleteDepartment.isError && (
            <p role="alert" className="mt-4 text-sm text-destructive">
              {getApiErrorMessage(
                deleteDepartment.error,
                "Не удалось удалить департамент.",
                "Нельзя удалить департамент, пока у него есть дочерние подразделения.",
              )}
            </p>
          )}

          <div className="mt-6 flex justify-end gap-2">
            <Button
              type="button"
              variant="outline"
              onClick={() => handleOpenChange(false)}
              disabled={deleteDepartment.isPending}
            >
              Отмена
            </Button>
            <Button
              type="button"
              variant="outline"
              className="border-destructive/30 text-destructive hover:bg-destructive/5 hover:text-destructive"
              disabled={deleteDepartment.isPending}
              onClick={() => deleteDepartment.mutate()}
            >
              {deleteDepartment.isPending ? "Удаляем…" : "Удалить"}
            </Button>
          </div>
        </AlertDialog.Popup>
      </AlertDialog.Portal>
    </AlertDialog.Root>
  );
}
