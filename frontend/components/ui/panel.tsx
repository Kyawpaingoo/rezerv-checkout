import type { ReactNode } from "react";

type PanelProps = {
  title?: string;
  children: ReactNode;
  className?: string;
};

export function Panel({ title, children, className = "" }: PanelProps) {
  return (
    <section className={`rounded-md border border-zinc-200 bg-white ${className}`}>
      {title && (
        <h2 className="border-b border-zinc-200 px-5 py-3 text-sm font-semibold text-zinc-900">{title}</h2>
      )}
      <div className="p-5">{children}</div>
    </section>
  );
}
