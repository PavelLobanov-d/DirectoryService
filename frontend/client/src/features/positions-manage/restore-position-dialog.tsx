"use client";

import { useState } from "react";
import { useRouter } from "next/navigation";
import { AlertDialog } from "@base-ui/react/alert-dialog";
import { RotateCcw } from "lucide-react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { PositionsApi } from "@/entities/positions/api";
import { getApiErrorMessage } from "@/shared/api/get-api-error-message";
import { Button } from "@/shared/components/ui/button";

type RestorePositionDialogProps = {
  positionId: string;
  positionName: string;
};

export default function RestorePositionDialog({
  positionId,
  positionName,
}: RestorePositionDialogProps) {
  const router = useRouter();
  const queryClient = useQueryClient();
  const [open, setOpen] = useState(false);

  const restorePosition = useMutation({
    mutationFn: () => PositionsApi.restorePosition(positionId),
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ["positions"] }),
        queryClient.invalidateQueries({
          queryKey: ["statistics", "position", positionId],
        }),
      ]);
      setOpen(false);
      router.refresh();
    },
  });

  const handleOpenChange = (nextOpen: boolean) => {
    if (nextOpen) {
      restorePosition.reset();
    }
    if (!restorePosition.isPending) {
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
              Восстановить должность?
            </AlertDialog.Title>
            <AlertDialog.Description className="text-sm text-muted-foreground">
              Должность «{positionName}» снова станет активной.
            </AlertDialog.Description>
          </div>

          {restorePosition.isError && (
            <p role="alert" className="mt-4 text-sm text-destructive">
              {getApiErrorMessage(
                restorePosition.error,
                "Не удалось восстановить должность.",
              )}
            </p>
          )}

          <div className="mt-6 flex justify-end gap-2">
            <Button
              type="button"
              variant="outline"
              onClick={() => handleOpenChange(false)}
              disabled={restorePosition.isPending}
            >
              Отмена
            </Button>
            <Button
              type="button"
              disabled={restorePosition.isPending}
              onClick={() => restorePosition.mutate()}
            >
              {restorePosition.isPending ? "Восстанавливаем…" : "Восстановить"}
            </Button>
          </div>
        </AlertDialog.Popup>
      </AlertDialog.Portal>
    </AlertDialog.Root>
  );
}
