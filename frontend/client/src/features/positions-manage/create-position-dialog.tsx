"use client";

import { useState, type FormEvent } from "react";
import { Dialog } from "@base-ui/react/dialog";
import { Plus, X } from "lucide-react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { z } from "zod";
import type {
  CreatePositionMatrixDto,
  GetPositionMatrixResponse,
} from "@/entities/positions/types";
import { PositionsApi } from "@/entities/positions/api";
import { getApiErrorMessage } from "@/shared/api/get-api-error-message";
import { Button } from "@/shared/components/ui/button";
import { Input } from "@/shared/components/ui/input";
import PositionHierarchyPicker from "./position-hierarchy-picker";

type CreatePositionDialogProps = {
  parentPosition?: Pick<GetPositionMatrixResponse, "id" | "name" | "path">;
};

const createPositionSchema = z.object({
  name: z
    .string()
    .trim()
    .transform((value) => value.replace(/\s+/g, " "))
    .pipe(
      z
        .string()
        .min(3, "Название должности должно содержать не менее 3 символов.")
        .max(150, "Название должности не должно превышать 150 символов."),
    ),
  slug: z
    .string()
    .trim()
    .pipe(
      z
        .string()
        .min(1, "Введите slug должности.")
        .regex(
          /^[a-z0-9]{1,150}$/,
          "Slug должен содержать только строчные латинские буквы и цифры.",
        ),
    ),
  parentPositionMatrixId: z.string().nullable(),
});

export default function CreatePositionDialog({
  parentPosition,
}: CreatePositionDialogProps) {
  const queryClient = useQueryClient();
  const [open, setOpen] = useState(false);
  const [name, setName] = useState("");
  const [slug, setSlug] = useState("");
  const [parentPositionMatrixId, setParentPositionMatrixId] = useState<
    string | null
  >(null);
  const [fieldErrors, setFieldErrors] = useState<{
    name?: string;
    slug?: string;
  }>({});

  const positionsQuery = useQuery({
    queryKey: ["positions", "all"],
    queryFn: PositionsApi.getAll,
    enabled: open && !parentPosition,
  });

  const createPosition = useMutation({
    mutationFn: (position: CreatePositionMatrixDto) =>
      PositionsApi.createPosition(position),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ["positions"] });
      setName("");
      setSlug("");
      setParentPositionMatrixId(parentPosition?.id ?? null);
      setOpen(false);
    },
  });

  const handleOpenChange = (nextOpen: boolean) => {
    if (nextOpen) {
      createPosition.reset();
      setFieldErrors({});
      setParentPositionMatrixId(parentPosition?.id ?? null);
    }
    setOpen(nextOpen);
  };

  const handleSubmit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();

    const validation = createPositionSchema.safeParse({
      name,
      slug,
      parentPositionMatrixId: parentPosition?.id ?? parentPositionMatrixId,
    });

    if (!validation.success) {
      setFieldErrors({
        name: validation.error.issues.find((issue) => issue.path[0] === "name")
          ?.message,
        slug: validation.error.issues.find((issue) => issue.path[0] === "slug")
          ?.message,
      });
      return;
    }

    setFieldErrors({});
    createPosition.mutate(validation.data);
  };

  const optionsError = parentPosition ? null : positionsQuery.error;
  const optionsLoading = !parentPosition && positionsQuery.isLoading;

  return (
    <Dialog.Root open={open} onOpenChange={handleOpenChange}>
      <Button type="button" onClick={() => handleOpenChange(true)}>
        <Plus aria-hidden="true" />
        {parentPosition
          ? "Добавить подчинённую должность"
          : "Создать должность"}
      </Button>
      <Dialog.Portal>
        <Dialog.Backdrop className="fixed inset-0 z-50 bg-black/50 transition-opacity data-ending-style:opacity-0 data-starting-style:opacity-0" />
        <Dialog.Popup className="fixed left-1/2 top-1/2 z-50 max-h-[calc(100vh-2rem)] w-[calc(100%-2rem)] max-w-lg -translate-x-1/2 -translate-y-1/2 overflow-y-auto rounded-xl border bg-background p-6 text-foreground shadow-lg outline-none">
          <div className="mb-6 flex items-start justify-between gap-4">
            <div>
              <Dialog.Title className="text-lg font-semibold">
                {parentPosition
                  ? "Новая подчинённая должность"
                  : "Новая должность"}
              </Dialog.Title>
              <Dialog.Description className="mt-1 text-sm text-muted-foreground">
                {parentPosition
                  ? `Укажите название и slug для должности, подчинённой «${parentPosition.name}».`
                  : "Укажите название, slug и при необходимости родительскую должность."}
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
              <label htmlFor="create-position-name" className="text-sm font-medium">
                Название
              </label>
              <Input
                id="create-position-name"
                name="name"
                value={name}
                onChange={(event) => {
                  setName(event.target.value);
                  setFieldErrors((current) => ({ ...current, name: undefined }));
                  createPosition.reset();
                }}
                maxLength={150}
                disabled={createPosition.isPending}
                aria-invalid={Boolean(fieldErrors.name)}
                aria-describedby={
                  fieldErrors.name ? "create-position-name-error" : undefined
                }
              />
              {fieldErrors.name && (
                <p
                  id="create-position-name-error"
                  role="alert"
                  className="text-sm text-destructive"
                >
                  {fieldErrors.name}
                </p>
              )}
            </div>

            <div className="space-y-2">
              <label htmlFor="create-position-slug" className="text-sm font-medium">
                Slug
              </label>
              <Input
                id="create-position-slug"
                name="slug"
                value={slug}
                onChange={(event) => {
                  setSlug(event.target.value);
                  setFieldErrors((current) => ({ ...current, slug: undefined }));
                  createPosition.reset();
                }}
                maxLength={150}
                autoCapitalize="none"
                disabled={createPosition.isPending}
                aria-invalid={Boolean(fieldErrors.slug)}
                aria-describedby={
                  fieldErrors.slug ? "create-position-slug-error" : undefined
                }
              />
              {fieldErrors.slug && (
                <p
                  id="create-position-slug-error"
                  role="alert"
                  className="text-sm text-destructive"
                >
                  {fieldErrors.slug}
                </p>
              )}
            </div>

            <div className="space-y-2">
              <label
                htmlFor="create-position-parent"
                className="text-sm font-medium"
              >
                Родительская должность
              </label>
              {parentPosition ? (
                <p className="rounded-md border bg-muted/30 px-3 py-2 text-sm">
                  {parentPosition.path} — {parentPosition.name}
                </p>
              ) : (
                <>
                  <PositionHierarchyPicker
                    positions={positionsQuery.data ?? []}
                    selectedId={parentPositionMatrixId}
                    onSelect={(positionId) => {
                      setParentPositionMatrixId(positionId);
                      createPosition.reset();
                    }}
                  />
                  {optionsLoading && (
                    <p role="status" className="text-xs text-muted-foreground">
                      Загружаем должности…
                    </p>
                  )}
                  {optionsError && (
                    <p role="alert" className="text-sm text-destructive">
                      {getApiErrorMessage(
                        optionsError,
                        "Не удалось загрузить список родительских должностей.",
                      )}
                      {" Можно создать корневую должность без выбора родителя."}
                    </p>
                  )}
                </>
              )}
            </div>

            {createPosition.isError && (
              <p role="alert" className="text-sm text-destructive">
                {getApiErrorMessage(
                  createPosition.error,
                  "Не удалось создать должность.",
                  "Должность с таким названием или slug уже существует.",
                )}
              </p>
            )}

            <div className="flex justify-end gap-2 pt-2">
              <Button
                type="button"
                variant="outline"
                onClick={() => setOpen(false)}
                disabled={createPosition.isPending}
              >
                Отмена
              </Button>
              <Button type="submit" disabled={createPosition.isPending}>
                {createPosition.isPending ? "Создаём…" : "Создать"}
              </Button>
            </div>
          </form>
        </Dialog.Popup>
      </Dialog.Portal>
    </Dialog.Root>
  );
}
