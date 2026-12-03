"use client";

import { useMemo, useState } from "react";
import { ChevronRight } from "lucide-react";
import type { GetPositionMatrixResponse } from "@/entities/positions/types";
import { Button } from "@/shared/components/ui/button";
import { Input } from "@/shared/components/ui/input";

type PositionHierarchyPickerProps = {
  positions: GetPositionMatrixResponse[];
  selectedId: string | null;
  onSelect: (positionId: string | null) => void;
  inputId?: string;
};

export default function PositionHierarchyPicker({
  positions,
  selectedId,
  onSelect,
  inputId = "create-position-parent",
}: PositionHierarchyPickerProps) {
  const [expandedIds, setExpandedIds] = useState<Set<string>>(new Set());
  const positionsByParentId = useMemo(() => {
    const result = new Map<string, GetPositionMatrixResponse[]>();

    for (const position of positions) {
      const parentId = position.parentId ?? "";
      const siblings = result.get(parentId) ?? [];
      siblings.push(position);
      result.set(parentId, siblings);
    }

    return result;
  }, [positions]);
  const rootPositions = positionsByParentId.get("") ?? [];
  const selectedPosition = positions.find(
    (position) => position.id === selectedId,
  );
  const selectedLabel = selectedPosition
    ? `${selectedPosition.name} — ${selectedPosition.path}`
    : "";

  const togglePosition = (positionId: string) => {
    setExpandedIds((current) => {
      const next = new Set(current);
      if (next.has(positionId)) {
        next.delete(positionId);
      } else {
        next.add(positionId);
      }
      return next;
    });
  };

  const renderPositions = (
    items: GetPositionMatrixResponse[],
    level: number,
  ): React.ReactNode => (
    <ul
      role={level === 0 ? "tree" : "group"}
      aria-label={level === 0 ? "Иерархия должностей" : undefined}
      className={level === 0 ? "space-y-1" : "mt-1 space-y-1"}
    >
      {items.map((position) => {
        const children = positionsByParentId.get(position.id) ?? [];
        const isExpanded = expandedIds.has(position.id);
        const hasChildren = children.length > 0;

        return (
          <li
            key={position.id}
            role="treeitem"
            aria-level={level + 1}
            aria-selected={selectedId === position.id}
            aria-expanded={hasChildren ? isExpanded : undefined}
          >
            <div
              className="flex items-center gap-1"
              style={{ paddingLeft: `${level * 20}px` }}
            >
              <button
                type="button"
                disabled={!hasChildren}
                onClick={() => togglePosition(position.id)}
                aria-expanded={hasChildren ? isExpanded : undefined}
                aria-label={`${isExpanded ? "Свернуть" : "Раскрыть"} ${position.name}`}
                className="rounded p-1 text-muted-foreground hover:bg-accent disabled:invisible"
              >
                <ChevronRight
                  aria-hidden="true"
                  className={`size-4 transition-transform ${
                    isExpanded ? "rotate-90" : ""
                  }`}
                />
              </button>
              <button
                type="button"
                aria-pressed={selectedId === position.id}
                onClick={() => onSelect(position.id)}
                className="min-w-0 flex-1 rounded px-2 py-1 text-left hover:bg-accent aria-pressed:bg-accent"
              >
                <span className="block truncate text-sm">{position.name}</span>
                <span className="block truncate text-xs text-muted-foreground">
                  {position.path}
                </span>
              </button>
            </div>
            {hasChildren && isExpanded && renderPositions(children, level + 1)}
          </li>
        );
      })}
    </ul>
  );

  return (
    <div className="space-y-2">
      <Input
        id={inputId}
        value={selectedLabel}
        placeholder="Корневая должность"
        readOnly
        aria-label="Выбранная родительская должность"
      />
      {selectedId !== null && (
        <Button
          type="button"
          variant="outline"
          size="sm"
          onClick={() => onSelect(null)}
          className="w-fit"
        >
          Очистить выбор
        </Button>
      )}
      {rootPositions.length > 0 ? (
        <div className="max-h-64 overflow-y-auto rounded-md border bg-background p-2">
          {renderPositions(rootPositions, 0)}
        </div>
      ) : (
        <p className="rounded-md border p-3 text-sm text-muted-foreground">
          Должности не найдены.
        </p>
      )}
    </div>
  );
}
