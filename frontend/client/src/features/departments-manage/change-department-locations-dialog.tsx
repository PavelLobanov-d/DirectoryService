"use client";

import { useState, type FormEvent } from "react";
import { Dialog } from "@base-ui/react/dialog";
import { Building2, X } from "lucide-react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { DepartmentsApi } from "@/entities/departments/api";
import { LocationsApi } from "@/entities/locations/api";
import { getApiErrorMessage } from "@/shared/api/get-api-error-message";
import { Button } from "@/shared/components/ui/button";
import type { LocationListItemDto } from "@/entities/locations/types";

type ChangeDepartmentLocationsDialogProps = {
  departmentId: string;
  locationIds: string[];
};

export default function ChangeDepartmentLocationsDialog({
  departmentId,
  locationIds,
}: ChangeDepartmentLocationsDialogProps) {
  const queryClient = useQueryClient();
  const [open, setOpen] = useState(false);
  const [selectedLocationIds, setSelectedLocationIds] =
    useState<string[]>(locationIds);

  const locationsQuery = useQuery({
    queryKey: ["locations", "list", "department-options"],
    queryFn: LocationsApi.getAll,
    enabled: open,
  });

  const updateLocations = useMutation({
    mutationFn: async (nextLocationIds: string[]) => {
      const currentIds = new Set(locationIds);
      const nextIds = new Set(nextLocationIds);
      const additions = nextLocationIds.filter((id) => !currentIds.has(id));
      const removals = locationIds.filter((id) => !nextIds.has(id));
      const results = await Promise.allSettled([
        ...additions.map((id) => DepartmentsApi.linkLocation(departmentId, id)),
        ...removals.map((id) =>
          DepartmentsApi.detachLocation(departmentId, id),
        ),
      ]);
      const errors = results
        .filter((result) => result.status === "rejected")
        .map((result) =>
          result.status === "rejected"
            ? getApiErrorMessage(
                result.reason,
                "Не удалось изменить привязку офиса.",
              )
            : "",
        );

      if (errors.length > 0) {
        throw new Error(
          `Не удалось применить все изменения офисов: ${errors.join("; ")}`,
        );
      }
    },
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({
          queryKey: ["departments", "details", departmentId],
        }),
        queryClient.invalidateQueries({ queryKey: ["locations", "details"] }),
        queryClient.invalidateQueries({ queryKey: ["locations", "list"] }),
      ]);
      setOpen(false);
    },
    onError: async () => {
      await Promise.all([
        queryClient.invalidateQueries({
          queryKey: ["departments", "details", departmentId],
        }),
        queryClient.invalidateQueries({ queryKey: ["locations", "details"] }),
        queryClient.invalidateQueries({ queryKey: ["locations", "list"] }),
      ]);
    },
  });

  const handleOpenChange = (nextOpen: boolean) => {
    if (nextOpen) {
      updateLocations.reset();
      setSelectedLocationIds(locationIds);
    }
    setOpen(nextOpen);
  };

  const handleSubmit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    updateLocations.mutate(selectedLocationIds);
  };

  const optionsError = locationsQuery.error;
  const changed =
    selectedLocationIds.length !== locationIds.length ||
    selectedLocationIds.some((id) => !locationIds.includes(id));

  return (
    <Dialog.Root open={open} onOpenChange={handleOpenChange}>
      <Button
        type="button"
        variant="outline"
        onClick={() => handleOpenChange(true)}
      >
        <Building2 aria-hidden="true" />
        Изменить офисы
      </Button>
      <Dialog.Portal>
        <Dialog.Backdrop className="fixed inset-0 z-50 bg-black/50 transition-opacity data-ending-style:opacity-0 data-starting-style:opacity-0" />
        <Dialog.Popup className="fixed left-1/2 top-1/2 z-50 max-h-[calc(100vh-2rem)] w-[calc(100%-2rem)] max-w-lg -translate-x-1/2 -translate-y-1/2 overflow-y-auto rounded-xl border bg-background p-6 text-foreground shadow-lg outline-none">
          <div className="mb-6 flex items-start justify-between gap-4">
            <div>
              <Dialog.Title className="text-lg font-semibold">
                Изменить офисы департамента
              </Dialog.Title>
              <Dialog.Description className="mt-1 text-sm text-muted-foreground">
                Отметьте офисы, которые должны быть связаны с департаментом.
              </Dialog.Description>
            </div>
            <Dialog.Close
              aria-label="Закрыть"
              className="rounded-md p-1 text-muted-foreground hover:bg-muted"
            >
              <X aria-hidden="true" className="size-4" />
            </Dialog.Close>
          </div>

          <form onSubmit={handleSubmit} className="space-y-4">
            {locationsQuery.isLoading && (
              <p role="status" className="text-sm text-muted-foreground">
                Загружаем офисы…
              </p>
            )}
            {optionsError && (
              <p role="alert" className="text-sm text-destructive">
                {getApiErrorMessage(optionsError, "Не удалось загрузить офисы.")}
              </p>
            )}
            {locationsQuery.data && (
              <LocationChoices
                locations={locationsQuery.data}
                selectedIds={selectedLocationIds}
                disabled={updateLocations.isPending}
                onChange={(nextIds) => {
                  setSelectedLocationIds(nextIds);
                  updateLocations.reset();
                }}
              />
            )}
            {updateLocations.isError && (
              <p role="alert" className="text-sm text-destructive">
                {getApiErrorMessage(
                  updateLocations.error,
                  "Не удалось изменить список офисов.",
                )}
              </p>
            )}

            <div className="flex justify-end gap-2 pt-2">
              <Button
                type="button"
                variant="outline"
                onClick={() => setOpen(false)}
                disabled={updateLocations.isPending}
              >
                Отмена
              </Button>
              <Button
                type="submit"
                disabled={
                  updateLocations.isPending ||
                  locationsQuery.isLoading ||
                  Boolean(optionsError) ||
                  !changed
                }
              >
                {updateLocations.isPending ? "Сохраняем…" : "Сохранить"}
              </Button>
            </div>
          </form>
        </Dialog.Popup>
      </Dialog.Portal>
    </Dialog.Root>
  );
}

function LocationChoices({
  locations,
  selectedIds,
  disabled,
  onChange,
}: {
  locations: LocationListItemDto[];
  selectedIds: string[];
  disabled: boolean;
  onChange: (locationIds: string[]) => void;
}) {
  return locations.length > 0 ? (
    <div className="max-h-72 space-y-2 overflow-y-auto rounded-md border p-3">
      {locations.map((location) => (
        <label
          key={location.id}
          className="flex cursor-pointer items-start gap-3 rounded-md p-2 hover:bg-muted/60"
        >
          <input
            type="checkbox"
            checked={selectedIds.includes(location.id)}
            disabled={disabled}
            onChange={(event) => {
              const nextIds = event.target.checked
                ? [...selectedIds, location.id]
                : selectedIds.filter((id) => id !== location.id);
              onChange(nextIds);
            }}
            className="mt-1 accent-primary"
          />
          <span className="min-w-0">
            <span className="block text-sm font-medium">{location.name}</span>
            <span className="block text-xs text-muted-foreground">
              {location.address}
            </span>
          </span>
        </label>
      ))}
    </div>
  ) : (
    <p className="text-sm text-muted-foreground">Офисы не найдены.</p>
  );
}
