// Only format known seed decorations for display. Editors, identifiers,
// search, attendance actions and archived documents use the original data.
export function activityTitle(value = "") {
  return value.replace(/^\[DEMO GK\] +(?=\S)/, "")
    .replace(/^(Hỗ trợ hội nghị khoa|Dọn sân sau mưa) \(DEMO\)$/, "$1");
}

export function activityLocation(value = "") {
  if (value === "Cơ sở DEMO") return "Khuôn viên trường";
  return value.replace(/^Cơ sở DEMO · /, "");
}

export function activityDescription(value = "") {
  if (/^Công việc A(?:[1-9]|10), dữ liệu giả lập DEMO\.$/.test(value)) return "";
  return value.replace(/^Dữ liệu giả lập cho báo cáo giữa kỳ\. /, "");
}

export function studentName(value?: string | null) {
  return value?.replace(/^(Sinh viên [ABC]) \(DEMO\)$/, "$1");
}

export function facultyName(value: string) {
  return value === "CNTT (DEMO)" ? "Công nghệ thông tin" : value;
}
