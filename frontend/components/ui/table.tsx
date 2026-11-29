import type { ReactNode } from "react";

type CellProps = {
  children?: ReactNode;
  className?: string;
};

export function Table({ children }: { children: ReactNode }) {
  return (
    <div className="overflow-x-auto rounded-md border border-zinc-200 bg-white">
      <table className="w-full text-left text-sm">{children}</table>
    </div>
  );
}

export function TableHead({ children }: { children: ReactNode }) {
  return (
    <thead className="border-b border-zinc-200 bg-zinc-50">
      <tr>{children}</tr>
    </thead>
  );
}

export function TableBody({ children }: { children: ReactNode }) {
  return <tbody className="divide-y divide-zinc-100">{children}</tbody>;
}

export function Th({ children, className = "" }: CellProps) {
  return <th className={`px-4 py-2.5 text-xs font-medium text-zinc-500 ${className}`}>{children}</th>;
}

export function Td({ children, className = "" }: CellProps) {
  return <td className={`px-4 py-3 align-top text-zinc-900 ${className}`}>{children}</td>;
}
