"use client";

import { useState, type FormEvent } from "react";
import { Dialog } from "@base-ui/react/dialog";
import { Plus, X } from "lucide-react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import type { CreateLocationDto } from "@/entities/locations/types";
import { LocationsApi } from "@/entities/locations/api";
import { getApiErrorMessage } from "@/shared/api/get-api-error-message";
import { Button } from "@/shared/components/ui/button";
import { Input } from "@/shared/components/ui/input";

export default function CreateLocationDialog() {
  const queryClient = useQueryClient();
  const [open, setOpen] = useState(false);
  const [name, setName] = useState("");
  const [address, setAddress] = useState("");
  const [fieldErrors, setFieldErrors] = useState<{
    name?: string;
    address?: string;
  }>({});

  const createLocation = useMutation({
    mutationFn: (location: CreateLocationDto) =>
      LocationsApi.createLocation(location),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ["locations", "list"] });
      setName("");
      setAddress("");
      setOpen(false);
    },
  });

  const handleOpenChange = (nextOpen: boolean) => {
    if (nextOpen) {
      createLocation.reset();
      setFieldErrors({});
    }
    setOpen(nextOpen);
  };

  const handleSubmit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();

    const trimmedName = name.trim();
    const trimmedAddress = address.trim();
    const nextFieldErrors: typeof fieldErrors = {};

    if (!trimmedName) {
      nextFieldErrors.name = "Введите название локации.";
    } else if (trimmedName.length < 3) {
      nextFieldErrors.name =
        "Название локации должно содержать не менее 3 символов.";
    } else if (trimmedName.length > 150) {
      nextFieldErrors.name =
        "Название локации не должно превышать 150 символов.";
    }

    if (!trimmedAddress) {
      nextFieldErrors.address = "Введите адрес локации.";
    } else if (trimmedAddress.length < 3) {
      nextFieldErrors.address =
        "Адрес локации должен содержать не менее 3 символов.";
    } else if (trimmedAddress.length > 150) {
      nextFieldErrors.address =
        "Адрес локации не должен превышать 150 символов.";
    }

    setFieldErrors(nextFieldErrors);
    if (Object.keys(nextFieldErrors).length > 0) {
      return;
    }

    createLocation.mutate({
      name: trimmedName,
      address: trimmedAddress,
    });
  };

  return (
    <Dialog.Root open={open} onOpenChange={handleOpenChange}>
      <Button type="button" onClick={() => handleOpenChange(true)}>
        <Plus aria-hidden="true" />
        Создать локацию
      </Button>
      <Dialog.Portal>
        <Dialog.Backdrop className="fixed inset-0 z-50 bg-black/50 transition-opacity data-ending-style:opacity-0 data-starting-style:opacity-0" />
        <Dialog.Popup className="fixed left-1/2 top-1/2 z-50 w-[calc(100%-2rem)] max-w-lg -translate-x-1/2 -translate-y-1/2 rounded-xl border bg-background p-6 text-foreground shadow-lg outline-none">
          <div className="mb-6 flex items-start justify-between gap-4">
            <div>
              <Dialog.Title className="text-lg font-semibold">
                Новая локация
              </Dialog.Title>
              <Dialog.Description className="mt-1 text-sm text-muted-foreground">
                Укажите название и адрес новой локации.
              </Dialog.Description>
            </div>
            <Dialog.Close
              aria-label="Закрыть"
              className="rounded-md p-1 text-muted-foreground hover:bg-muted"
            >
              <X aria-hidden="true" className="size-4" />
            </Dialog.Close>
          </div>

          <form onSubmit={handleSubmit} noValidate className="space-y-4">
            <div className="space-y-2">
              <label htmlFor="location-name" className="text-sm font-medium">
                Название
              </label>
              <Input
                id="location-name"
                name="name"
                value={name}
                onChange={(event) => {
                  setName(event.target.value);
                  setFieldErrors((current) => ({ ...current, name: undefined }));
                  createLocation.reset();
                }}
                autoComplete="organization"
                maxLength={150}
                disabled={createLocation.isPending}
                aria-invalid={Boolean(fieldErrors.name)}
                aria-describedby={
                  fieldErrors.name ? "location-name-error" : undefined
                }
              />
              {fieldErrors.name && (
                <p
                  id="location-name-error"
                  role="alert"
                  className="text-sm text-destructive"
                >
                  {fieldErrors.name}
                </p>
              )}
            </div>

            <div className="space-y-2">
              <label htmlFor="location-address" className="text-sm font-medium">
                Адрес
              </label>
              <Input
                id="location-address"
                name="address"
                value={address}
                onChange={(event) => {
                  setAddress(event.target.value);
                  setFieldErrors((current) => ({
                    ...current,
                    address: undefined,
                  }));
                  createLocation.reset();
                }}
                autoComplete="street-address"
                maxLength={150}
                disabled={createLocation.isPending}
                aria-invalid={Boolean(fieldErrors.address)}
                aria-describedby={
                  fieldErrors.address ? "location-address-error" : undefined
                }
              />
              {fieldErrors.address && (
                <p
                  id="location-address-error"
                  role="alert"
                  className="text-sm text-destructive"
                >
                  {fieldErrors.address}
                </p>
              )}
            </div>

            {createLocation.isError && (
              <p role="alert" className="text-sm text-destructive">
                {getApiErrorMessage(
                  createLocation.error,
                  "Не удалось создать локацию.",
                )}
              </p>
            )}

            <div className="flex justify-end gap-2 pt-2">
              <Button
                type="button"
                variant="outline"
                onClick={() => setOpen(false)}
                disabled={createLocation.isPending}
              >
                Отмена
              </Button>
              <Button type="submit" disabled={createLocation.isPending}>
                {createLocation.isPending ? "Создаём…" : "Создать"}
              </Button>
            </div>
          </form>
        </Dialog.Popup>
      </Dialog.Portal>
    </Dialog.Root>
  );
}
