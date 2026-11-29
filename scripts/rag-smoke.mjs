import assert from "node:assert/strict";
import fs from "node:fs";
const base = process.env.SMOKE_API_BASE_URL ?? "http://localhost:5080/api";
const password = process.env.Demo__Password;
assert(password, "Load scripts/local-env.ps1 to configure the DEMO credentials.");
async function request(path, token, body) {
  const response = await fetch(base + path, {
    method: body ? "POST" : "GET",
    headers: { "Content-Type": "application/json", ...(token ? { Authorization: "Bearer " + token } : {}) },
    body: body ? JSON.stringify(body) : undefined,
    signal: AbortSignal.timeout(45000),
  });
  const data = await response.json();
  assert(response.ok, JSON.stringify({ status: response.status, code: data.code, message: data.message }));
  return data;
}
const login = await request("/auth/login", null, { username: "demo.student.a", password });
const questions = [
  "Điều kiện để đăng ký một đợt lao động là gì?",
  "Nếu tôi vắng mặt thì có được công nhận giờ không?",
  "Sinh viên phải hoàn thành bao nhiêu giờ để tốt nghiệp?",
];
const report = [];
let passed = true;
for (const [index, question] of questions.entries()) {
  const conversation = await request("/ai/conversations", login.accessToken, {});
  try {
    const result = await request("/ai/conversations/" + conversation.id + "/messages", login.accessToken, { message: question });
    report.push({ question, conversationId: conversation.id, answer: result.answer, citations: result.citations });
    assert.equal(result.errorCode, null);
    if (index < 2) {
      assert(result.citations.length > 0, "Expected verified citations.");
      assert(result.citations.every(citation => citation.isDemo), "Expected DEMO sources.");
      assert.match(result.answer, /DEMO/i);
    } else {
      assert.equal(result.citations.length, 0, "No source supports a graduation-hour threshold.");
      assert.doesNotMatch(result.answer, /\d/);
      assert.match(result.answer, /thông tin|căn cứ/i);
    }
    const history = await request("/ai/conversations/" + conversation.id + "/messages", login.accessToken);
    assert.equal(history.items[0].answer, result.answer);
    console.log(JSON.stringify({ status: "pass", ...report.at(-1) }));
  } catch (error) {
    passed = false;
    console.log(JSON.stringify({ status: "fail", question, message: error.message }));
  }
}
fs.mkdirSync(".local", { recursive: true });
fs.writeFileSync(".local/rag-smoke-report.json", JSON.stringify(report, null, 2));
if (!passed) process.exitCode = 1;
