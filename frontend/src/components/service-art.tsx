type Service = "activities" | "registrations" | "profile";

export function ServiceArt({ kind }: { kind: Service }) {
  return (
    <svg className="service-art" viewBox="0 0 164 148" aria-hidden="true" fill="none" strokeLinecap="round" strokeLinejoin="round">
      <circle cx="89" cy="81" r="59" fill="currentColor" opacity=".08"/>
      <ellipse cx="85" cy="133" rx="59" ry="6" fill="currentColor" opacity=".13"/>
      <path d="M20 45v10m-5-5h10m110-18v12m-6-6h12" stroke="currentColor" strokeWidth="3" opacity=".6"/>
      {kind === "activities" ? (
        <>
          <g transform="rotate(12 91 79)">
            <rect x="52" y="19" width="82" height="107" rx="10" fill="#0c604b"/>
            <rect x="47" y="17" width="82" height="106" rx="10" fill="#2ba675"/>
            <rect x="54" y="25" width="68" height="90" rx="6" fill="white"/>
            <rect x="69" y="13" width="38" height="16" rx="5" fill="#f9c35b"/>
            <path d="M83 46h26M83 65h26M83 84h17" stroke="#b8dacb" strokeWidth="5"/>
            <path d="m64 45 4 4 7-9m-11 24 4 4 7-9m-11 24 4 4 7-9" stroke="#21956a" strokeWidth="3.5"/>
          </g>
          <path d="M45 124Q9 120 11 83q36 5 34 41M42 110Q22 70 45 59q18 17-3 51" fill="#77bf60"/>
          <path d="M43 129q-4-20-20-34m20 29q-4-30 1-49" stroke="#197356" strokeWidth="3"/>
          <circle cx="118" cy="108" r="26" fill="#087658"/>
          <path d="M118 97v22m-11-11h22" stroke="white" strokeWidth="6"/>
        </>
      ) : kind === "registrations" ? (
        <>
          <g transform="rotate(-9 80 80)">
            <rect x="27" y="36" width="105" height="88" rx="12" fill="#2855ad"/>
            <rect x="24" y="30" width="104" height="88" rx="11" fill="#fff"/>
            <path d="M24 58V41q0-11 11-11h82q11 0 11 11v17z" fill="#568be4"/>
            <path d="M45 22v18m31-18v18m31-18v18" stroke="#244b90" strokeWidth="7"/>
            <path d="M42 73h63M42 91h63" stroke="#c1d8fa" strokeWidth="10" strokeDasharray="1 20"/>
            <rect x="57" y="84" width="14" height="14" rx="4" fill="#427de1"/>
          </g>
          <circle cx="117" cy="105" r="28" fill="#ffca64"/>
          <circle cx="117" cy="105" r="21" fill="#fff9e5"/>
          <path d="M117 91v14l10 5" stroke="#284575" strokeWidth="4"/>
        </>
      ) : (
        <>
          <g transform="rotate(-9 79 70)">
            <rect x="26" y="23" width="98" height="98" rx="9" fill="#edac45"/>
            <rect x="22" y="19" width="98" height="98" rx="9" fill="white"/>
            <rect x="29" y="26" width="84" height="84" rx="5" stroke="#f4cc72" strokeWidth="3"/>
            <path d="M52 46h38" stroke="#d89432" strokeWidth="7"/>
            <path d="M45 60h52m-52 12h37M45 91h19" stroke="#ebd7ae" strokeWidth="5"/>
          </g>
          <path d="m94 98-10 36 15-5 10 11 7-39m2-3 10 36 9-12 15 1-17-36" fill="#ef8050"/>
          <circle cx="115" cy="84" r="31" fill="#f3ab2d"/>
          <circle cx="115" cy="84" r="24" fill="#ffd870" stroke="#fff4bb" strokeWidth="3"/>
          <path d="m114 68 5 10 12 2-8 9 1 11-10-6-10 5 2-12-8-8 11-1z" fill="#fff"/>
        </>
      )}
    </svg>
  );
}
