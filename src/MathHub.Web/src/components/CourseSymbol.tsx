export function CourseSymbol({ context }: { context: string }) {
  return (
    <svg
      viewBox="0 0 48 48"
      fill="none"
      stroke="currentColor"
      strokeWidth="2.5"
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
    >
      {context === "elementary" ? (
        <>
          <rect x="8" y="8" width="32" height="32" rx="9" />
          <path d="M24 8v32M8 24h32" />
          <path d="M14 16h4m-2-2v4m14 13h4m-4 4h4" />
        </>
      ) : context === "intermediate" ? (
        <>
          <path d="M10 8v30h30M15 30l9-14 8 8 9-13" />
          <path d="M35 11h6v6" />
          <circle cx="24" cy="16" r="2" />
        </>
      ) : (
        <>
          <circle cx="24" cy="24" r="17" />
          <circle cx="24" cy="24" r="9" />
          <path d="m18 24 4 4 9-10" />
        </>
      )}
    </svg>
  );
}
