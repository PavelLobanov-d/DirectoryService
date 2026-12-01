"use client";

import { useState } from "react";
import { useRouter } from "next/navigation";
import { AlertDialog } from "@base-ui/react/alert-dialog";
import { Trash2 } from "lucide-react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { LocationsApi } from "@/entities/locations/api";
import { getApiErrorMessage } from "@/shared/api/get-api-error-message";
import { Button } from "@/shared/components/ui/button";

type DeleteLocationDialogProps = {
  locationId: string;
  locationName: string;
};

export default function DeleteLocationDialog({
  locationId,
  locationName,
}: DeleteLocationDialogProps) {
  const router = useRouter();
  const queryClient = useQueryClient();
  const [open, setOpen] = useState(false);

  const deleteLocation = useMutation({
    mutationFn: () => LocationsApi.deleteLocation(locationId),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ["locations", "list"] });
      queryClient.removeQueries({
        queryKey: ["locations", "details", locationId],
      });
      setOpen(false);
      router.push("/locations");
    },
  });

  const handleOpenChange = (nextOpen: boolean) => {
    if (nextOpen) {
      deleteLocation.reset();
    }
    if (!deleteLocation.isPending) {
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
        Удалить локацию
      </Button>
      <AlertDialog.Portal>
        <AlertDialog.Backdrop className="fixed inset-0 z-50 bg-black/50 transition-opacity data-ending-style:opacity-0 data-starting-style:opacity-0" />
        <AlertDialog.Popup className="fixed left-1/2 top-1/2 z-50 w-[calc(100%-2rem)] max-w-md -translate-x-1/2 -translate-y-1/2 rounded-xl border bg-background p-6 text-foreground shadow-lg outline-none">
          <div className="space-y-2">
            <AlertDialog.Title className="text-lg font-semibold">
              Удалить локацию?
            </AlertDialog.Title>
            <AlertDialog.Description className="text-sm text-muted-foreground">
              Локация «{locationName}» будет удалена. Связи с департаментами
              будут удалены и не восстановятся при восстановлении офиса.
            </AlertDialog.Description>
          </div>

          {deleteLocation.isError && (
            <p role="alert" className="mt-4 text-sm text-destructive">
              {getApiErrorMessage(
                deleteLocation.error,
                "Не удалось удалить локацию.",
              )}
            </p>
          )}

          <div className="mt-6 flex justify-end gap-2">
            <Button
              type="button"
              variant="outline"
              onClick={() => handleOpenChange(false)}
              disabled={deleteLocation.isPending}
            >
              Отмена
            </Button>
            <Button
              type="button"
              variant="outline"
              className="border-destructive/30 text-destructive hover:bg-destructive/5 hover:text-destructive"
              disabled={deleteLocation.isPending}
              onClick={() => deleteLocation.mutate()}
            >
              {deleteLocation.isPending ? "Удаляем…" : "Удалить"}
            </Button>
          </div>
        </AlertDialog.Popup>
      </AlertDialog.Portal>
    </AlertDialog.Root>
  );
}
