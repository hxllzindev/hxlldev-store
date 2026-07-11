#!/usr/bin/env python3
from pathlib import Path
import re
import unittest


ROOT = Path(__file__).resolve().parents[1]
FRONTEND = ROOT / "orders-service" / "wwwroot"


class FrontendSecurityTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.script = (FRONTEND / "dashboard.js").read_text(encoding="utf-8")
        cls.all_text = "\n".join(
            path.read_text(encoding="utf-8") for path in FRONTEND.iterdir() if path.is_file()
        )

    def test_frontend_contains_no_credential_inputs_or_headers(self):
        for value in ["X-API-Key", "apiKey", 'type="password"', "Authorization", "Bearer "]:
            self.assertNotIn(value, self.all_text)

    def test_frontend_contains_no_personal_fields(self):
        lowered = self.all_text.lower()
        for value in ["email", "cpf", "address", "endereco", "telefone", "phone", "creditcard", "cardnumber"]:
            self.assertNotIn(value, lowered)

    def test_frontend_does_not_render_raw_payloads_or_errors(self):
        for value in ["innerHTML", "outerHTML", "insertAdjacentHTML", "console.error", "err.message", "e.data"]:
            self.assertNotIn(value, self.script)

    def test_requests_are_same_origin(self):
        self.assertNotRegex(self.script, r"https?://")
        self.assertIn('credentials: "same-origin"', self.script)

    def test_common_secret_patterns_are_absent(self):
        patterns = [
            r"AKIA[0-9A-Z]{16}", r"AIza[0-9A-Za-z_-]{30,}", r"sk-[A-Za-z0-9_-]{20,}",
            r"-----BEGIN (?:RSA |EC |OPENSSH )?PRIVATE KEY-----",
        ]
        for pattern in patterns:
            self.assertIsNone(re.search(pattern, self.all_text))


if __name__ == "__main__":
    unittest.main()
