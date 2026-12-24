// Match complete words. Specific tasks and places take precedence over general cleaning.
const topics = [
  ["recycling", /\b(rac|tai che|phe lieu|chat thai|ve chai)\b/],
  ["gardening", /\b(vuon|cay|bon hoa|trong hoa|tuoi hoa|cat co|nho co|lam co|phat co|tia canh)\b/],
  ["moving", /\b(van chuyen|di doi|chuyen do|chuyen phong|chuyen dia diem|khieng|khuan vac|tai lieu|ho so|thung hang)\b/],
  ["event", /\b(su kien|hoi nghi|hoi thao|san khau|hoi truong|van nghe|le tot nghiep|khai giang|le hoi|tuyen sinh)\b/],
  ["library", /\b(thu vien|phong doc|xep sach|gia sach|ke sach|thu thu)\b/],
  ["classroom", /\b(giang duong|phong hoc|lop hoc|phong thi|ban ghe)\b/],
  ["lounge", /\b(sinh hoat|phong chung|phong cho|ky tuc xa|ktx|phong nghi)\b/],
  ["courtyard", /\b(san truong|san bong|san the thao|khuon vien|quet san|don san|cong truong|loi di|quet la|ngoai troi)\b/],
  ["cleaning", /\b(ve sinh|lau don|lau chui|quet don|don dep|lau san|lam sach|tong ve sinh|hanh lang)\b/],
] as const;

function topicFor(text = "") {
  const normalized = text.toLowerCase().normalize("NFD").replace(/\p{M}/gu, "")
    .replace(/đ/g, "d").replace(/[^a-z0-9]+/g, " ");
  return topics.find(([, pattern]) => pattern.test(normalized))?.[0];
}

export function ActivityCover({ title, location }: { title: string; location: string }) {
  const topic = topicFor(title) ?? topicFor(location) ?? "campus";
  return <div className="activity-cover" data-topic={topic} aria-hidden="true" />;
}
