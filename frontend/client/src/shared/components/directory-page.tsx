import { List } from "lucide-react";

type DirectoryPageProps = {
  title: string;
  description: string;
  emptyTitle: string;
  emptyDescription: string;
};

export default function DirectoryPage({
  title,
  description,
  emptyTitle,
  emptyDescription,
}: DirectoryPageProps) {
  return (
    <div className="mx-auto max-w-6xl">
      <header className="mb-8">
        <p className="text-sm font-medium text-primary">Справочник</p>
        <h1 className="mt-2 text-3xl font-semibold tracking-tight sm:text-4xl">
          {title}
        </h1>
        <p className="mt-3 max-w-2xl text-sm leading-6 text-muted-foreground sm:text-base">
          {description}
        </p>
      </header>

      <section
        aria-labelledby="directory-heading"
        className="overflow-hidden rounded-xl border bg-card"
      >
        <div className="border-b px-6 py-5">
          <h2 id="directory-heading" className="text-lg font-semibold">
            {title}
          </h2>
        </div>

        <div className="flex min-h-72 flex-col items-center justify-center px-6 py-12 text-center">
          <div className="mb-4 flex size-12 items-center justify-center rounded-xl bg-primary/10 text-primary">
            <List aria-hidden="true" className="size-6" />
          </div>
          <h3 className="text-base font-semibold">{emptyTitle}</h3>
          <p className="mt-2 max-w-md text-sm leading-6 text-muted-foreground">
            {emptyDescription}
          </p>
        </div>
      </section>
    </div>
  );
}
