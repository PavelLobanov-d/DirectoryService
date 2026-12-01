"use client";

import { useEffect, useState, type FormEvent } from "react";
import { Dialog } from "@base-ui/react/dialog";
import { GitBranch, Plus, X } from "lucide-react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { z } from "zod";
import { DepartmentsApi } from "@/entities/departments/api";
import type {
  CreateDepartmentDto,
  DepartmentTreeSearchItemResponse,
} from "@/entities/departments/types";
import { LocationsApi } from "@/entities/locations/api";
import { PositionsApi } from "@/entities/positions/api";
import { getApiErrorMessage } from "@/shared/api/get-api-error-message";
import { Button } from "@/shared/components/ui/button";
import { Input } from "@/shared/components/ui/input";
import DepartmentHierarchyPicker from "./department-hierarchy-picker";

type SelectedParent = {
  id: string;
  label: string;
};

const createDepartmentSchema = (hasAvailablePositions: boolean) =>
  z.object({
    name: z
      .string()
      .trim()
      .min(1, "Введите название департамента.")
      .min(3, "Название департамента должно содержать не менее 3 символов.")
      .max(150, "Название департамента не должно превышать 150 символов."),
    slug: z
      .string()
      .trim()
      .min(1, "Введите slug департамента.")
      .regex(
        /^[a-z0-9]{1,150}$/,
        "Slug должен содержать только строчные латинские буквы и цифры.",
      ),
    parentDepartment: z
      .boolean()
      .refine(
        (hasSearch) => !hasSearch,
        "Выберите департамент из результатов поиска или очистите поле.",
      ),
    chiefPositionMatrixId: z
      .string()
      .min(
        1,
        hasAvailablePositions
          ? "Выберите должность руководителя."
          : "Для выбранного родителя нет доступных должностей руководителя.",
      ),
  });

export default function CreateDepartmentDialog() {
  const queryClient = useQueryClient();
  const [open, setOpen] = useState(false);
  const [name, setName] = useState("");
  const [slug, setSlug] = useState("");
  const [parentSearch, setParentSearch] = useState("");
  const [debouncedParentSearch, setDebouncedParentSearch] = useState("");
  const [selectedParent, setSelectedParent] = useState<SelectedParent | null>(
    null,
  );
  const [showHierarchy, setShowHierarchy] = useState(false);
  const [chiefPositionMatrixId, setChiefPositionMatrixId] = useState("");
  const [locationsId, setLocationsId] = useState<string[]>([]);
  const [fieldErrors, setFieldErrors] = useState<{
    name?: string;
    slug?: string;
    parentDepartment?: string;
    chiefPositionMatrixId?: string;
  }>({});

  const normalizedParentSearch = parentSearch.trim();
  const normalizedDebouncedParentSearch = debouncedParentSearch.trim();
  useEffect(() => {
    const timeoutId = window.setTimeout(
      () => setDebouncedParentSearch(parentSearch),
      250,
    );

    return () => window.clearTimeout(timeoutId);
  }, [parentSearch]);

  const parentSearchQuery = useQuery({
    queryKey: ["departments", "search", normalizedDebouncedParentSearch],
    queryFn: () => DepartmentsApi.searchTree(normalizedDebouncedParentSearch),
    enabled: open && normalizedDebouncedParentSearch.length >= 2,
  });
  const selectedParentQuery = useQuery({
    queryKey: ["departments", "details", selectedParent?.id],
    queryFn: () => {
      if (!selectedParent) {
        throw new Error("Не выбран родительский департамент.");
      }

      return DepartmentsApi.getById(selectedParent.id);
    },
    enabled: open && Boolean(selectedParent),
  });
  const positionsQuery = useQuery({
    queryKey: ["positions", "all"],
    queryFn: PositionsApi.getAll,
    enabled: open,
  });
  const locationsQuery = useQuery({
    queryKey: ["locations", "list", "department-options"],
    queryFn: LocationsApi.getAll,
    enabled: open,
  });

  const availablePositions =
    positionsQuery.data?.filter((position) =>
      selectedParent
        ? Boolean(selectedParentQuery.data?.chiefPositionId) &&
          position.parentId === selectedParentQuery.data?.chiefPositionId
        : position.parentId === null,
    ) ?? [];

  const createDepartment = useMutation({
    mutationFn: (department: CreateDepartmentDto) =>
      DepartmentsApi.createDepartment(department),
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ["departments"] }),
        queryClient.invalidateQueries({ queryKey: ["locations", "list"] }),
      ]);
      setName("");
      setSlug("");
      setParentSearch("");
      setSelectedParent(null);
      setShowHierarchy(false);
      setChiefPositionMatrixId("");
      setLocationsId([]);
      setOpen(false);
    },
  });

  const handleOpenChange = (nextOpen: boolean) => {
    if (nextOpen) {
      createDepartment.reset();
      setFieldErrors({});
    } else {
      setShowHierarchy(false);
    }
    setOpen(nextOpen);
  };

  const handleSubmit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();

    const validation = createDepartmentSchema(
      availablePositions.length > 0,
    ).safeParse({
      name,
      slug,
      parentDepartment: Boolean(normalizedParentSearch),
      chiefPositionMatrixId,
    });

    if (!validation.success) {
      const nextFieldErrors = validation.error.issues.reduce<
        typeof fieldErrors
      >((errors, issue) => {
        const field = issue.path[0];
        if (
          (field === "name" ||
            field === "slug" ||
            field === "parentDepartment" ||
            field === "chiefPositionMatrixId") &&
          !errors[field]
        ) {
          errors[field] = issue.message;
        }
        return errors;
      }, {});
      setFieldErrors(nextFieldErrors);
      return;
    }

    setFieldErrors({});
    createDepartment.mutate({
      name: validation.data.name,
      slug: validation.data.slug,
      parentDepartmentId: selectedParent?.id ?? null,
      chiefPositionMatrixId,
      locationsId,
    });
  };

  const optionsError = positionsQuery.error ?? locationsQuery.error;
  const optionsLoading =
    positionsQuery.isLoading || locationsQuery.isLoading;
  const isParentSearchReady =
    normalizedParentSearch.length >= 2 &&
    normalizedParentSearch === normalizedDebouncedParentSearch;
  const parentOptions = isParentSearchReady
    ? (parentSearchQuery.data ?? [])
    : [];
  const getParentPath = (department: DepartmentTreeSearchItemResponse) =>
    [...department.ancestors.map((ancestor) => ancestor.name), department.name]
      .join(" / ");

  const selectParent = (parent: SelectedParent) => {
    setSelectedParent(parent);
    setParentSearch("");
    setChiefPositionMatrixId("");
    setShowHierarchy(false);
    setFieldErrors((current) => ({
      ...current,
      parentDepartment: undefined,
      chiefPositionMatrixId: undefined,
    }));
    createDepartment.reset();
  };

  return (
    <Dialog.Root open={open} onOpenChange={handleOpenChange}>
      <Button type="button" onClick={() => handleOpenChange(true)}>
        <Plus aria-hidden="true" />
        Создать департамент
      </Button>
      <Dialog.Portal>
        <Dialog.Backdrop className="fixed inset-0 z-50 bg-black/50 transition-opacity data-ending-style:opacity-0 data-starting-style:opacity-0" />
        <Dialog.Popup className="fixed left-1/2 top-1/2 z-50 max-h-[calc(100vh-2rem)] w-[calc(100%-2rem)] max-w-lg -translate-x-1/2 -translate-y-1/2 overflow-y-auto rounded-xl border bg-background p-6 text-foreground shadow-lg outline-none">
          <div className="mb-6 flex items-start justify-between gap-4">
            <div>
              <Dialog.Title className="text-lg font-semibold">
                Новый департамент
              </Dialog.Title>
              <Dialog.Description className="mt-1 text-sm text-muted-foreground">
                Укажите название, родителя и должность руководителя.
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
            {optionsLoading && (
              <p role="status" className="text-sm text-muted-foreground">
                Загружаем данные для формы…
              </p>
            )}
            {optionsError && (
              <p role="alert" className="text-sm text-destructive">
                {getApiErrorMessage(
                  optionsError,
                  "Не удалось загрузить данные для формы.",
                )}
              </p>
            )}

            <div className="space-y-2">
              <label htmlFor="department-name" className="text-sm font-medium">
                Название
              </label>
              <Input
                id="department-name"
                name="name"
                value={name}
                onChange={(event) => {
                  setName(event.target.value);
                  setFieldErrors((current) => ({ ...current, name: undefined }));
                  createDepartment.reset();
                }}
                maxLength={150}
                disabled={createDepartment.isPending}
                aria-invalid={Boolean(fieldErrors.name)}
                aria-describedby={
                  fieldErrors.name ? "department-name-error" : undefined
                }
              />
              {fieldErrors.name && (
                <p
                  id="department-name-error"
                  role="alert"
                  className="text-sm text-destructive"
                >
                  {fieldErrors.name}
                </p>
              )}
            </div>

            <div className="space-y-2">
              <label htmlFor="department-slug" className="text-sm font-medium">
                Slug
              </label>
              <Input
                id="department-slug"
                name="slug"
                value={slug}
                onChange={(event) => {
                  setSlug(event.target.value);
                  setFieldErrors((current) => ({ ...current, slug: undefined }));
                  createDepartment.reset();
                }}
                maxLength={150}
                autoCapitalize="none"
                disabled={createDepartment.isPending}
                aria-invalid={Boolean(fieldErrors.slug)}
                aria-describedby={
                  fieldErrors.slug ? "department-slug-error" : undefined
                }
              />
              {fieldErrors.slug && (
                <p
                  id="department-slug-error"
                  role="alert"
                  className="text-sm text-destructive"
                >
                  {fieldErrors.slug}
                </p>
              )}
            </div>

            <div className="space-y-2">
              <label
                htmlFor="department-parent-search"
                className="text-sm font-medium"
              >
                Родительский департамент
              </label>
              <div className="flex flex-col gap-2 sm:flex-row">
                <Input
                  id="department-parent-search"
                  className="min-w-0 flex-1"
                  value={parentSearch}
                  onChange={(event) => {
                    setParentSearch(event.target.value);
                    setFieldErrors((current) => ({
                      ...current,
                      parentDepartment: undefined,
                    }));
                    createDepartment.reset();
                  }}
                  placeholder="Поиск по названию (от 2 символов)"
                  autoComplete="off"
                  aria-invalid={Boolean(fieldErrors.parentDepartment)}
                  aria-describedby={
                    fieldErrors.parentDepartment
                      ? "department-parent-error"
                      : undefined
                  }
                  disabled={
                    optionsLoading ||
                    Boolean(optionsError) ||
                    createDepartment.isPending
                  }
                />
                <Button
                  type="button"
                  variant="outline"
                  onClick={() => {
                    const next = !showHierarchy;
                    setShowHierarchy(next);
                    if (next) {
                      setParentSearch("");
                      setFieldErrors((current) => ({
                        ...current,
                        parentDepartment: undefined,
                      }));
                    }
                  }}
                  disabled={
                    optionsLoading ||
                    Boolean(optionsError) ||
                    createDepartment.isPending
                  }
                  className="w-full sm:w-auto"
                >
                  <GitBranch aria-hidden="true" />
                  {showHierarchy ? "Скрыть иерархию" : "Выбрать по иерархии"}
                </Button>
              </div>
              {fieldErrors.parentDepartment && (
                <p
                  id="department-parent-error"
                  role="alert"
                  className="text-sm text-destructive"
                >
                  {fieldErrors.parentDepartment}
                </p>
              )}
              {selectedParent ? (
                <div className="flex items-center justify-between gap-2 rounded-md border px-3 py-2 text-sm">
                  <span className="min-w-0 truncate">
                    Выбран: {selectedParent.label}
                  </span>
                  <Button
                    type="button"
                    variant="ghost"
                    size="icon-sm"
                    aria-label="Очистить родительский департамент"
                    onClick={() => {
                      setSelectedParent(null);
                      setChiefPositionMatrixId("");
                      setFieldErrors((current) => ({
                        ...current,
                        parentDepartment: undefined,
                        chiefPositionMatrixId: undefined,
                      }));
                      createDepartment.reset();
                    }}
                    disabled={createDepartment.isPending}
                  >
                    <X aria-hidden="true" />
                  </Button>
                </div>
              ) : (
                <p className="text-xs text-muted-foreground">
                  Необязательно: без выбора будет создан корневой департамент.
                </p>
              )}
              {showHierarchy && (
                <DepartmentHierarchyPicker onSelect={selectParent} />
              )}
              {selectedParentQuery.isLoading && (
                <p role="status" className="text-sm text-muted-foreground">
                  Загружаем данные родительского департамента…
                </p>
              )}
              {selectedParentQuery.isError && (
                <p role="alert" className="text-sm text-destructive">
                  {getApiErrorMessage(
                    selectedParentQuery.error,
                    "Не удалось загрузить родительский департамент.",
                  )}
                </p>
              )}
              {normalizedParentSearch.length === 1 && (
                <p className="text-xs text-muted-foreground">
                  Введите не менее двух символов для поиска.
                </p>
              )}
              {normalizedParentSearch.length >= 2 &&
                (!isParentSearchReady || parentSearchQuery.isLoading) && (
                  <p role="status" className="text-sm text-muted-foreground">
                    Ищем департаменты…
                  </p>
                )}
              {isParentSearchReady && parentSearchQuery.isError && (
                <p role="alert" className="text-sm text-destructive">
                  {getApiErrorMessage(
                    parentSearchQuery.error,
                    "Не удалось найти департаменты.",
                  )}
                </p>
              )}
              {isParentSearchReady &&
                parentSearchQuery.isSuccess &&
                parentOptions.length === 0 && (
                  <p className="text-sm text-muted-foreground">
                    Департаменты не найдены.
                  </p>
                )}
              {isParentSearchReady && parentOptions.length > 0 && (
                <select
                  aria-label="Результаты поиска родительского департамента"
                  size={Math.min(parentOptions.length, 5)}
                  value=""
                  onChange={(event) => {
                    const selected = parentOptions.find(
                      (department) => department.id === event.target.value,
                    );
                    if (selected) {
                      selectParent({
                        id: selected.id,
                        label: getParentPath(selected),
                      });
                    }
                  }}
                  className="w-full rounded-md border border-input bg-background px-3 py-2 text-sm"
                >
                  <option value="" disabled>
                    Выберите родительский департамент
                  </option>
                  {parentOptions.map((department) => (
                    <option key={department.id} value={department.id}>
                      {getParentPath(department)}
                    </option>
                  ))}
                </select>
              )}
              {selectedParent &&
                selectedParentQuery.data?.chiefPositionId === null && (
                  <p className="text-sm text-destructive">
                    У выбранного департамента не задана должность руководителя.
                  </p>
                )}
            </div>

            <div className="space-y-2">
              <label
                htmlFor="department-chief-position"
                className="text-sm font-medium"
              >
                Должность руководителя
              </label>
              <select
                id="department-chief-position"
                value={chiefPositionMatrixId}
                onChange={(event) => {
                  setChiefPositionMatrixId(event.target.value);
                  setFieldErrors((current) => ({
                    ...current,
                    chiefPositionMatrixId: undefined,
                  }));
                }}
                disabled={
                  optionsLoading ||
                  Boolean(optionsError) ||
                  availablePositions.length === 0 ||
                  createDepartment.isPending
                }
                aria-invalid={Boolean(fieldErrors.chiefPositionMatrixId)}
                aria-describedby={
                  fieldErrors.chiefPositionMatrixId
                    ? "department-chief-position-error"
                    : undefined
                }
                className="w-full rounded-md border border-input bg-background px-3 py-2 text-sm"
              >
                <option value="">Выберите должность</option>
                {availablePositions.map((position) => (
                  <option key={position.id} value={position.id}>
                    {position.path} — {position.name}
                  </option>
                ))}
              </select>
              {fieldErrors.chiefPositionMatrixId && (
                <p
                  id="department-chief-position-error"
                  role="alert"
                  className="text-sm text-destructive"
                >
                  {fieldErrors.chiefPositionMatrixId}
                </p>
              )}
            </div>

            <div className="space-y-2">
              <label
                htmlFor="department-locations"
                className="text-sm font-medium"
              >
                Локации
              </label>
              <select
                id="department-locations"
                multiple
                size={4}
                value={locationsId}
                onChange={(event) =>
                  setLocationsId(
                    Array.from(
                      event.currentTarget.selectedOptions,
                      (option) => option.value,
                    ),
                  )
                }
                disabled={
                  optionsLoading ||
                  Boolean(optionsError) ||
                  createDepartment.isPending
                }
                className="w-full rounded-md border border-input bg-background px-3 py-2 text-sm"
              >
                {(locationsQuery.data ?? []).map((location) => (
                  <option key={location.id} value={location.id}>
                    {location.name} — {location.address}
                  </option>
                ))}
              </select>
              <p className="text-xs text-muted-foreground">
                Для выбора нескольких локаций используйте Ctrl или Cmd.
              </p>
            </div>

            {createDepartment.isError && (
              <p role="alert" className="text-sm text-destructive">
                {getApiErrorMessage(
                  createDepartment.error,
                  "Не удалось создать департамент. Попробуйте ещё раз.",
                )}
              </p>
            )}

            <div className="flex justify-end gap-2 pt-2">
              <Button
                type="button"
                variant="outline"
                onClick={() => setOpen(false)}
                disabled={createDepartment.isPending}
              >
                Отмена
              </Button>
              <Button
                type="submit"
                disabled={
                  optionsLoading ||
                  Boolean(optionsError) ||
                  createDepartment.isPending
                }
              >
                {createDepartment.isPending ? "Создаём…" : "Создать"}
              </Button>
            </div>
          </form>
        </Dialog.Popup>
      </Dialog.Portal>
    </Dialog.Root>
  );
}
