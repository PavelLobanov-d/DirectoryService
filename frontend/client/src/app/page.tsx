import Link from "next/link";
import {
  ArrowUpRight,
  BriefcaseBusiness,
  Building2,
  Network,
} from "lucide-react";
import {
  Card,
  CardDescription,
  CardFooter,
  CardHeader,
  CardTitle,
} from "@/shared/components/ui/card";

const directories = [
  {
    title: "Офисы",
    description: "Адреса и информация об офисах организации.",
    href: "/locations",
    icon: Building2,
  },
  {
    title: "Должности",
    description: "Справочник должностей сотрудников.",
    href: "/positions",
    icon: BriefcaseBusiness,
  },
  {
    title: "Департаменты",
    description: "Структура и подразделения организации.",
    href: "/departments",
    icon: Network,
  },
];

export default function Home() {
  return (
    <div className="mx-auto max-w-6xl">
      <header className="mb-8">
        <p className="text-sm font-medium text-primary">Главная</p>
        <h1 className="mt-2 text-3xl font-semibold tracking-tight sm:text-4xl">
          Справочники
        </h1>
        <p className="mt-3 max-w-2xl text-sm leading-6 text-muted-foreground sm:text-base">
          Выберите раздел для просмотра справочной информации.
        </p>
      </header>

      <nav
        aria-label="Разделы справочника"
        className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3"
      >
        {directories.map(({ title, description, href, icon: Icon }) => (
          <Link
            key={href}
            href={href}
            className="group rounded-xl focus-visible:outline-2 focus-visible:outline-offset-4 focus-visible:outline-ring"
          >
            <Card className="h-full transition-colors group-hover:bg-accent/40">
              <CardHeader>
                <span className="mb-2 flex size-10 items-center justify-center rounded-lg bg-primary/10 text-primary">
                  <Icon aria-hidden="true" className="size-5" />
                </span>
                <CardTitle>{title}</CardTitle>
                <CardDescription className="leading-6">
                  {description}
                </CardDescription>
              </CardHeader>
              <CardFooter className="mt-auto justify-between">
                <span className="text-sm font-medium">Открыть раздел</span>
                <ArrowUpRight
                  aria-hidden="true"
                  className="size-4 text-muted-foreground transition-transform group-hover:-translate-y-0.5 group-hover:translate-x-0.5"
                />
              </CardFooter>
            </Card>
          </Link>
        ))}
      </nav>
    </div>
  );
}
