import { useId } from "react";

/** Decorative campus drawn in layers. The outer hills can crop on narrow screens. */
export function CampusSkyline() {
  const id = useId();
  return (
    <svg className="campus-skyline" viewBox="0 0 1440 220" fill="none" aria-hidden="true">
      <defs>
        <g id={id + "-tree"}>
          <path fill="currentColor" d="M0-16C-53-16-30-97 0-97S53-16 0-16Z" />
          <path d="M0 1v-64m-14 15 14 15 13-21" stroke="#115848" strokeWidth="4" strokeLinecap="round" />
        </g>
        <g id={id + "-poplar"}>
          <ellipse cy="-62" rx="18" ry="62" fill="currentColor" />
          <path d="M0 1v-75m-8 18 8 18 9-26" stroke="#115848" strokeWidth="3" strokeLinecap="round" />
        </g>
        <g id={id + "-wing"}>
          <path fill="#a5dac1" d="M0 0h184v98H0z" />
          <path stroke="#479b7e" strokeWidth="7" d="M-6 0h196"/>
          <path stroke="#5ea98f" strokeWidth="18" strokeDasharray="16 12" d="M14 22h160M14 53h160M14 84h160"/>
          <path stroke="#d7eed4" strokeWidth="4" d="M0 37h184M0 68h184"/>
        </g>
        <g id={id + "-lamp"} stroke="#0f5146" strokeWidth="4">
          <path d="M0 0v-60m-12 0h24"/>
          <circle cy="-67" r="8" fill="#ffdf86" strokeWidth="3"/>
        </g>
      </defs>
      <circle cx="862" cy="112" r="74" fill="#fff1be" />
      <g className="sky-clouds" fill="#dff4eb">
        <path d="M370 77q6-21 34-16 22-41 54-5 24-9 40 21zM950 48q7-18 34-14 22-38 48 1 32-6 36 13z"/>
      </g>
      <g className="sky-birds" stroke="#468871" strokeWidth="3.5" strokeLinecap="round">
        <path d="M536 36q12-2 18 10 5-13 18-14m10 28q8 0 13 7 4-10 13-11m328 26q9-1 13 7 4-11 14-11"/>
      </g>
      <path fill="#cdebdc" d="M0 97Q120 36 279 106T589 129L820 144Q1002 70 1140 98Q1330 130 1440 46V220H0Z"/>
      <path fill="#91d6ad" d="M0 110Q176 168 318 126T680 166Q905 188 1111 122T1440 125V220H0Z"/>
      <use href={"#" + id + "-wing"} x="473" y="110"/>
      <use href={"#" + id + "-wing"} x="783" y="110"/>
      <path d="M720 75V12" stroke="#135a49" strokeWidth="3" />
      <path className="campus-flag" fill="#f4ac47" d="M722 12c15-7 24 7 43 0l-4 10 4 9c-19 7-28-7-43 0Z"/>
      <path fill="#ecf7df" d="m633 101 87-45 87 45v107H633z"/>
      <path d="m622 105 98-52 98 52M630 108h180" stroke="#207461" strokeWidth="7" strokeLinejoin="round"/>
      <circle cx="720" cy="85" r="13" stroke="#509d82" strokeWidth="4"/>
      <path d="M720 77v9l6 3" stroke="#207461" strokeWidth="2.5" strokeLinecap="round"/>
      <path fill="#448f78" d="M644 120h152v82H644z"/>
      <path d="M662 118v84m29-84v84m58-84v84m29-84v84" stroke="#e1f3d9" strokeWidth="13"/>
      <path d="M704 200v-45a16 16 0 0 1 32 0v45" fill="#165947"/>
      <path d="M633 194h174m-185 8h196" stroke="#a7d9b9" strokeWidth="8"/>
      {[190,306,430,505,596,844,935,1010,1134,1250].map((x,i) => (
        <use key={x} href={"#" + id + (i % 3 === 0 ? "-poplar" : "-tree")} x={x} y={i % 2 ? 185 : 202}
          color={i % 2 ? "#42a37c" : "#69be89"} />
      ))}
      <path fill="#298669" d="M0 132q113-46 224 10t249 33q111-17 193 39h125q110-65 253-37t239-43q98-42 157-11v97H0Z"/>
      {[96,356,552,888,1084,1344].map(x => <use key={x} href={"#" + id + "-lamp"} x={x} y={206}/>)}
      {[50,140,265,388,1052,1175,1300,1390].map((x,i) => (
        <use key={x} href={"#" + id + (i % 2 ? "-poplar" : "-tree")} x={x} y={i % 2 ? 187 : 164} color="#196c57"/>
      ))}
      <path fill="#073c33" d="M0 150Q125 132 230 176T548 192Q627 187 658 205H782Q842 178 932 194T1200 175Q1350 124 1440 151V220H0Z"/>
    </svg>
  );
}
