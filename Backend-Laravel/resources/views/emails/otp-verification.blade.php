<!doctype html>
<html lang="en">
<head>
    <meta charset="utf-8">
    <meta name="viewport" content="width=device-width, initial-scale=1">
    <title>PeoplePulse HR verification</title>
</head>
<body style="font-family: Arial, sans-serif; max-width: 480px; margin: 0 auto; padding: 24px; background: #0d1117; color: #c9d1d9; border-radius: 12px; border: 1px solid #2a313c;">
    <h2 style="margin: 0 0 8px; color: #ffffff;">PeoplePulse HR Verification</h2>
    <p style="margin: 0 0 18px; color: #8b949e; font-size: 14px;">
        Hello {{ $fullName }}, use the one-time code below to sign in as <strong>{{ $role }}</strong>:
    </p>
    <div style="font-size: 28px; font-weight: 700; letter-spacing: 6px; text-align: center; padding: 14px; background: #161b22; border: 1px solid #2a313c; border-radius: 8px; color: #ffffff;">
        {{ $otpCode }}
    </div>
    <p style="margin: 18px 0 0; color: #8b949e; font-size: 12px;">
        This code expires in 10 minutes. If you did not request this code, you can safely ignore this email.
    </p>
</body>
</html>
