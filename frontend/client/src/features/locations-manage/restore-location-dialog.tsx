"use client";

import { useState } from "react";
import { useRouter } from "next/navigation";
import { AlertDialog } from "@base-ui/react/alert-dialog";
import { RotateCcw } from "lucide-react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { LocationsApi } from "@/entities/locations/api";
import { getApiErrorMessage } from "@/shared/api/get-api-error-message";
import { Button } from "@/shared/components/ui/button";

type RestoreLocationDialogProps = {
  locationId: string;
  locationName: string;
};

export default function RestoreLocationDialog({
  locationId,
  locationName,
}: RestoreLocationDialogProps) {
  const router = useRouter();
  const queryClient = useQueryClient();
  const [open, setOpen] = useState(false);

  const restoreLocation = useMutation({
    mutationFn: () => LocationsApi.restoreLocation(locationId),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ["locations", "list"] });
      queryClient.removeQueries({
        queryKey: ["locations", "details", locationId],
      });
      setOpen(false);
      router.replace(`/locations/${locationId}`);
    },
  });

  const handleOpenChange = (nextOpen: boolean) => {
    if (nextOpen) {
      restoreLocation.reset();
    }
    if (!restoreLocation.isPending) {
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
              Восстановить офис?
            </AlertDialog.Title>
            <AlertDialog.Description className="text-sm text-muted-foreground">
              Офис «{locationName}» снова появится в списке. Удалённые связи с
              департаментами не восстанавливаются.
            </AlertDialog.Description>
          </div>

          {restoreLocation.isError && (
            <p role="alert" className="mt-4 text-sm text-destructive">
              {getApiErrorMessage(
                restoreLocation.error,
                "Не удалось восстановить офис.",
              )}
            </p>
          )}

          <div className="mt-6 flex justify-end gap-2">
            <Button
              type="button"
              variant="outline"
              onClick={() => handleOpenChange(false)}
              disabled={restoreLocation.isPending}
            >
              Отмена
            </Button>
            <Button
              type="button"
              disabled={restoreLocation.isPending}
              onClick={() => restoreLocation.mutate()}
            >
              {restoreLocation.isPending ? "Восстанавливаем…" : "Восстановить"}
            </Button>
          </div>
        </AlertDialog.Popup>
      </AlertDialog.Portal>
    </AlertDialog.Root>
  );
}
