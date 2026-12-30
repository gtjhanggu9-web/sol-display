"""Admin utility to compute PBKDF2-HMAC-SHA256 salt + hash for Firebase Remote Config.
Run interactively on an admin machine; NEVER commit the promo code or output hash to Git.

Usage:
  python tools/hash_promo.py
"""
import getpass
import hashlib
import secrets

def main():
    code = getpass.getpass("Enter promo code (hidden): ").strip().lower()
    if not code:
        raise SystemExit("Empty code")
    salt = secrets.token_hex(32)
    iterations = 100000
    dk = hashlib.pbkdf2_hmac("sha256", code.encode("utf-8"), salt.encode("utf-8"), iterations, dklen=32)
    print("\nPaste these values into Firebase Console -> Remote Config (do NOT commit to Git):")
    print(f"  promo_enabled    = true")
    print(f"  promo_iterations = {iterations}")
    print(f"  promo_salt       = {salt}")
    print(f"  promo_code_hash  = {dk.hex()}")

if __name__ == "__main__":
    main()
