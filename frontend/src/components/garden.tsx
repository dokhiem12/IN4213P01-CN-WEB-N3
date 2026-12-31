export type GardenPlant = "grown" | "young" | "planned" | "empty";

const crowns = [
  ["#17654c", "#33945c", "#78bd59"],
  ["#0b5c50", "#21866a", "#52b884"],
  ["#487b36", "#7fad39", "#b7d74f"],
  ["#12624d", "#20965f", "#67c76b"],
];

/** A full tree represents one recognized session. Partial and upcoming sessions are sprouts. */
export function GardenTree({ plant, index }: { plant: GardenPlant; index: number }) {
  const [shade, mid, sun] = crowns[index % crowns.length];
  const pine = index % 3 === 1;
  return (
    <svg className={`garden-tree garden-tree-${plant}`} viewBox="0 0 64 84" aria-hidden="true"
      style={{ animationDelay: Math.min(index, 12) * 35 + "ms" }}>
      <ellipse cx="32" cy="76" rx="24" ry="4" fill="#498548" opacity=".22" />
      {plant === "empty" ? (
        <ellipse cx="32" cy="72" rx="20" ry="8" fill="#f8fff4" stroke="#84ad82" strokeWidth="2" strokeDasharray="4 3" />
      ) : (
        <path d="M15 76q4-12 17-10t17 10z" fill="#b37c4d" />
      )}
      {(plant === "planned" || plant === "young") && (
        <g fill={plant === "planned" ? "#e49a1e" : mid}>
          <path d="M30 71v-20h4v20zM32 54Q12 54 11 34q21 0 21 20M32 48q21-1 21-23-20 1-21 23" />
          <path d="M15 38q4 13 17 16M49 29Q35 34 32 48" fill="#fff" opacity=".35" />
        </g>
      )}
      {plant === "grown" && (
        <g transform={index % 3 === 0 ? "translate(3 7) scale(.91)" : undefined}>
          {pine ? (
            <>
              <path fill={shade} d="M32 16 5 59q26 9 54 0Z" />
              <path fill={mid} d="M32 8 9 45q20 9 46 0Z" />
              <path fill={sun} d="M32 2 15 31q17 7 34 0Z" />
              <path fill={shade} opacity=".45" d="M32 2q4 37-17 59 23 4 44-2L50 47l5-2-9-13 3-1Z" />
            </>
          ) : (
            <>
              <path fill={shade} d="M10 32Q5 14 23 13C31-1 53 8 52 25c14 7 11 28-1 30-8 12-28 11-34 3C0 58-3 39 10 32" />
              <path fill={mid} d="M10 32Q5 14 23 13C31-1 53 8 52 25q-8 0-8 9c-1 13-16 17-24 12-6 9-18 4-16-4q0-6 6-10" />
              <path fill={sun} d="M10 32Q5 14 23 13q9-12 23-3-13 0-15 13-12-3-16 9z" />
              <path d="m15 36 3-2m7-14 2-2m10 21 3-3m6 10 2-2" stroke="#dbef8c" strokeWidth="3" strokeLinecap="round" />
            </>
          )}
          <path d="m28 73 2-15-10-10 11 6 1-18 2 14 9-6-9 11 2 18Z" fill="#714529" />
          <path d="m30 73 2-17v17Z" fill="#d19755" />
          <path fill={mid} d="M18 76q-8-2-9-9 7 1 9 9-1-8 5-10 1 6-5 10m29 0q-6-1-6-8 6 3 6 8 1-8 8-9-1 7-8 9" />
        </g>
      )}
    </svg>
  );
}
