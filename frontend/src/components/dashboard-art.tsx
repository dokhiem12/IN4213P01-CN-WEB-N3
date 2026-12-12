import { CampusSkyline } from "./campus-skyline";

export function DashboardArt({ admin }: { admin: boolean }) {
  if (!admin) return <CampusSkyline />;
  return (
    <svg className="reports-art" viewBox="0 0 450 220" aria-hidden="true" fill="none">
      <g stroke="#96edc7" opacity=".45">
        <circle cx="245" cy="190" r="180" strokeDasharray="6 9" />
        <circle cx="245" cy="190" r="155" />
      </g>
      <g transform="translate(205 30) rotate(11)">
        <rect width="158" height="212" rx="17" fill="#1c9c78"/>
        <rect x="9" y="9" width="140" height="190" rx="12" fill="#edfff3"/>
        <rect x="43" y="-4" width="72" height="23" rx="7" fill="#ffbf50"/>
        {[48, 88, 128].map(y => (
          <g key={y} transform={"translate(26 " + y + ")"} strokeWidth="5" strokeLinecap="round">
            <path d="m0 3 6 6 11-14" stroke="#0c8868" strokeLinejoin="round"/>
            <path d="M34-1h65" stroke="#75c6a0"/>
            <path d="M34 10h47" stroke="#bfdfd4"/>
          </g>
        ))}
      </g>
      <g transform="translate(70 112) rotate(-9)">
        <rect width="132" height="90" rx="15" fill="#b9ed9b" stroke="#0f684e" strokeWidth="3"/>
        <path d="M25 66V54m27 12V40m27 26V47m27 19V22" stroke="#158166" strokeWidth="14" strokeLinecap="round"/>
      </g>
      <g transform="translate(373 81) rotate(35)">
        <rect width="24" height="108" rx="5" fill="#fece57"/>
        <path fill="#ed8933" d="M0 11h24v13H0zm0 15h7v82H0z"/>
        <path fill="#fff0be" d="M0 106h24l-12 29z"/>
        <path fill="#073932" d="M7 124h10l-5 11z"/>
      </g>
      <g fill="#ffe57e">
        <path d="M128 44q0 20 20 20-20 0-20 20 0-20-20-20 20 0 20-20"/>
        <path d="M392 31q0 14 14 14-14 0-14 14 0-14-14-14 14 0 14-14"/>
        <circle cx="57" cy="95" r="4"/><circle cx="392" cy="177" r="6"/>
      </g>
    </svg>
  );
}
