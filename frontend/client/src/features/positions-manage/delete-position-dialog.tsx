"use client";

import { useState } from "react";
import { useRouter } from "next/navigation";
import { AlertDialog } from "@base-ui/react/alert-dialog";
import { Trash2 } from "lucide-react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { PositionsApi } from "@/entities/positions/api";
import { getApiErrorMessage } from "@/shared/api/get-api-error-message";
import { Button } from "@/shared/components/ui/button";

type DeletePositionDialogProps = {
  positionId: string;
  positionName: string;
};

export default function DeletePositionDialog({
  positionId,
  positionName,
}: DeletePositionDialogProps) {
  const router = useRouter();
  const queryClient = useQueryClient();
  const [open, setOpen] = useState(false);

  const deletePosition = useMutation({
    mutationFn: () => PositionsApi.deletePosition(positionId),
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ["positions"] }),
        queryClient.invalidateQueries({ queryKey: ["departments"] }),
        queryClient.invalidateQueries({
          queryKey: ["statistics", "position", positionId],
        }),
      ]);
      queryClient.removeQueries({
        queryKey: ["positions", "details", positionId],
      });
      setOpen(false);
      router.push("/positions");
    },
  });

  const handleOpenChange = (nextOpen: boolean) => {
    if (nextOpen) {
      deletePosition.reset();
    }
    if (!deletePosition.isPending) {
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
              Удалить должность?
            </AlertDialog.Title>
            <AlertDialog.Description className="text-sm text-muted-foreground">
              Должность «{positionName}» будет удалена и отвязана от
              департаментов. Должности с подчинёнными или назначенные
              руководителями департаментов удалить нельзя.
            </AlertDialog.Description>
          </div>

          {deletePosition.isError && (
            <p role="alert" className="mt-4 text-sm text-destructive">
              {getApiErrorMessage(
                deletePosition.error,
                "Не удалось удалить должность.",
                "Должность нельзя удалить, пока у неё есть подчинённые или она назначена руководителем департамента.",
              )}
            </p>
          )}

          <div className="mt-6 flex justify-end gap-2">
            <Button
              type="button"
              variant="outline"
              onClick={() => handleOpenChange(false)}
              disabled={deletePosition.isPending}
            >
              Отмена
            </Button>
            <Button
              type="button"
              variant="outline"
              className="border-destructive/30 text-destructive hover:bg-destructive/5 hover:text-destructive"
              disabled={deletePosition.isPending}
              onClick={() => deletePosition.mutate()}
            >
              {deletePosition.isPending ? "Удаляем…" : "Удалить"}
            </Button>
          </div>
        </AlertDialog.Popup>
      </AlertDialog.Portal>
    </AlertDialog.Root>
  );
}
