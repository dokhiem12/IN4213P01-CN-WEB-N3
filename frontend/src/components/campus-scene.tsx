import Image from "next/image";

function Foliage() {
  return (
    <svg viewBox="0 0 172 162" className="foliage" fill="none">
      <path fill="#0b7654" d="M104 154C31 123 21 57 41 10c57 33 40 100 63 144Z"/>
      <path fill="#69b94e" d="M105 151c-22-44-13-95 45-120-4 60-22 83-45 120Z"/>
      <path fill="#159261" d="M101 153C42 153 13 126 2 85c49 2 80 36 99 68Z"/>
      <path fill="#b6d957" d="M96 154c26-47 52-57 74-52-10 34-34 53-74 52Z"/>
      <path d="M102 153Q53 75 47 33m54 120q-44-43-82-60m85 59q6-48 36-103m-37 105q21-27 51-43"
        stroke="#e9f7b7" strokeWidth="2.4" strokeLinecap="round"/>
    </svg>
  );
}

export function CampusScene() {
  return (
    <div className="campus-scene">
      <svg className="scene-sky" viewBox="0 0 650 490" fill="none" aria-hidden="true">
        <path d="M74 351C4 172 155 52 383 46c242-6 333 308 169 383C431 483 136 510 74 351Z" fill="#c3e399"/>
        <g className="scene-sun">
          <circle cx="148" cy="134" r="69" fill="#ffcf51"/>
          {Array.from({ length: 16 }, (_, i) => (
            <path key={i} d="M148 50v-19" stroke="#f9b52d" strokeWidth="6" strokeLinecap="round"
              transform={"rotate(" + i * 22.5 + " 148 134)"} />
          ))}
        </g>
        <path d="M520 75q11-23 33-10 25-49 59-9 26-6 32 19z" fill="#fff" />
        <path stroke="#0f664a" strokeWidth="4" strokeLinecap="round" d="M474 27q10-2 15 8 6-15 18-15m9 21q9-2 12 6 4-11 13-11"/>
      </svg>
      <div className="scene-photo">
        <Image src="/campus-volunteers.webp" alt="Sinh viên cùng trồng cây trong khuôn viên trường"
          fill sizes="(max-width: 720px) 95vw, (max-width: 1400px) 49vw, 630px" preload />
      </div>
      <div className="scene-garden" aria-hidden="true">
        <Foliage />
        <Foliage />
        <svg className="scene-flowers" viewBox="0 0 120 110">
          {[ [39,69,1], [91,82,.6], [66,23,.56] ].map(([x,y,s]) => (
            <g key={x} transform={"translate(" + x + " " + y + ") scale(" + s + ")"}>
              {Array.from({length: 7}, (_, i) =>
                <ellipse key={i} cy="-16" rx="8" ry="15" fill="#fffceb" transform={"rotate(" + i * 360/7 + ")"}/>
              )}
              <circle r="10" fill="#ffb51b"/>
            </g>
          ))}
        </svg>
        <svg className="hero-flight" viewBox="0 0 220 135" fill="none">
          <path className="flight-trail" d="M5 118C62 118 109 81 86 69C63 57 56 114 119 87Q152 73 171 43" stroke="#499574" strokeWidth="2.6" strokeDasharray="4 7" strokeLinecap="round"/>
          <g className="paper-plane">
            <path fill="#14815d" d="M138 26 211 6l-21 62-18-23-12 12 1-21Z"/>
            <path fill="#8fd39d" d="m160 57 1-21 50-30-41 36Z"/>
            <path fill="#024530" d="m160 57 10-15 6 3Z"/>
          </g>
        </svg>
      </div>
    </div>
  );
}
