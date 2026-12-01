"use client";

import { useEffect } from "react";
import { useRouter } from "next/navigation";
import { AlertTriangle, RotateCcw } from "lucide-react";
import { Button } from "@/shared/components/ui/button";

export default function ErrorBoundary({
  error,
  retry,
}: {
  error: unknown;
  retry: () => void;
}) {
  const router = useRouter();

  useEffect(() => {
    console.error(error);
  }, [error]);

  return (
    <section
      role="alert"
      className="flex min-h-96 items-center justify-center"
    >
      <div className="max-w-md text-center">
        <div className="mx-auto mb-4 flex size-12 items-center justify-center rounded-xl bg-destructive/10 text-destructive">
          <AlertTriangle aria-hidden="true" className="size-6" />
        </div>
        <h1 className="text-xl font-semibold">Что-то пошло не так</h1>
        <p className="mt-2 text-sm leading-6 text-muted-foreground">
          Не удалось отобразить этот раздел. Повторите попытку или вернитесь
          на главную страницу.
        </p>
        <div className="mt-5 flex justify-center gap-3">
          <Button type="button" onClick={retry}>
            <RotateCcw aria-hidden="true" />
            Повторить
          </Button>
          <Button
            type="button"
            variant="outline"
            onClick={() => {
              router.push("/");
            }}
          >
            На главную
          </Button>
        </div>
      </div>
    </section>
  );
}
