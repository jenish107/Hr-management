import {
  ArrowLeft,
  KeyRound,
  Lock,
  Mail,
  Moon,
  ShieldCheck,
  Sun,
  User,
} from 'lucide-react';
import { useState, type SubmitEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import { Button } from '../../components/common/Button';
import { appConfig } from '../../config/appConfig';
import { authService } from '../../features/auth';
import { useAuth } from '../../hooks/useAuth';
import { useTheme } from '../../hooks/useTheme';
import { ApiError } from '../../services/api';
import type { UserRole } from '../../types/auth.types';
import { isValidEmail } from '../../utils/validators';
import styles from './LoginPage.module.css';

type AuthMode = 'login' | 'signup';
type AuthStep = 'credentials' | 'otp';

export function LoginPage() {
  const navigate = useNavigate();
  const { loginSuccess } = useAuth();
  const { theme, toggleTheme } = useTheme();

  const [mode, setMode] = useState<AuthMode>('login');
  const [step, setStep] = useState<AuthStep>('credentials');
  const [role, setRole] = useState<UserRole>('Employee');

  const [fullName, setFullName] = useState('');
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [otp, setOtp] = useState('');

  const [infoMessage, setInfoMessage] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [userNotFound, setUserNotFound] = useState(false);
  const [submitting, setSubmitting] = useState(false);

  const switchMode = (nextMode: AuthMode) => {
    setMode(nextMode);
    setStep('credentials');
    setError(null);
    setInfoMessage(null);
    setUserNotFound(false);
    setOtp('');
  };

  const handleCredentialsSubmit = async (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault();
    setError(null);
    setInfoMessage(null);
    setUserNotFound(false);

    if (!isValidEmail(email)) {
      setError('Please enter a valid email address.');
      return;
    }

    if (mode === 'signup' && password.length < 6) {
      setError('Password must be at least 6 characters.');
      return;
    }

    setSubmitting(true);
    try {
      const challenge =
        mode === 'login'
          ? await authService.login({ email: email.trim(), password, role })
          : await authService.signup({
              fullName: fullName.trim(),
              email: email.trim(),
              password,
              role,
            });

      setInfoMessage(challenge.message);
      setStep('otp');
      setOtp('');
    } catch (err) {
      if (err instanceof ApiError && err.code === 'USER_NOT_FOUND') {
        setUserNotFound(true);
      }
      setError(err instanceof Error ? err.message : 'Authentication failed.');
    } finally {
      setSubmitting(false);
    }
  };

  const handleVerifyOtp = async (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault();
    setError(null);

    if (otp.trim().length !== 6) {
      setError('Please enter the 6-digit OTP sent to your email.');
      return;
    }

    setSubmitting(true);
    try {
      const session = await authService.verifyOtp({
        email: email.trim(),
        otp: otp.trim(),
        role,
      });
      loginSuccess(session);
      navigate('/dashboard', { replace: true });
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Invalid OTP code.');
    } finally {
      setSubmitting(false);
    }
  };

  const handleResendOtp = async () => {
    setError(null);
    setSubmitting(true);
    try {
      const challenge = await authService.resendOtp(email.trim(), role);
      setInfoMessage(challenge.message);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Unable to resend OTP.');
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className={styles.page}>
      <div className={styles.themeCorner}>
        <Button
          variant="secondary"
          onClick={toggleTheme}
          aria-label={theme === 'dark' ? 'Switch to light theme' : 'Switch to dark theme'}
        >
          {theme === 'dark' ? <Sun size={15} /> : <Moon size={15} />}
          <span>{theme === 'dark' ? 'Light' : 'Dark'}</span>
        </Button>
      </div>

      <div className={styles.card}>
        <div className={styles.brandRow}>
          <div className={styles.brandMark}>PP</div>
          <div>
            <h1 className={styles.brandTitle}>{appConfig.appName}</h1>
            <p className={styles.brandSubtitle}>
              Sign in as Employee or HR to access the workspace
            </p>
          </div>
        </div>

        {step === 'credentials' && (
          <>
            <div className={styles.modeTabs} role="tablist" aria-label="Authentication mode">
              <button
                type="button"
                role="tab"
                aria-selected={mode === 'login'}
                className={`${styles.modeTab} ${mode === 'login' ? styles.modeTabActive : ''}`}
                onClick={() => switchMode('login')}
              >
                Sign In
              </button>
              <button
                type="button"
                role="tab"
                aria-selected={mode === 'signup'}
                className={`${styles.modeTab} ${mode === 'signup' ? styles.modeTabActive : ''}`}
                onClick={() => switchMode('signup')}
              >
                Sign Up
              </button>
            </div>

            <div className={styles.roleGroup}>
              <span className={styles.fieldLabel}>Select Role</span>
              <div className={styles.roleGrid}>
                <button
                  type="button"
                  className={`${styles.roleCard} ${role === 'Employee' ? styles.roleCardActive : ''}`}
                  onClick={() => setRole('Employee')}
                >
                  <User size={16} />
                  <span>Employee</span>
                </button>
                <button
                  type="button"
                  className={`${styles.roleCard} ${role === 'HR' ? styles.roleCardActive : ''}`}
                  onClick={() => setRole('HR')}
                >
                  <ShieldCheck size={16} />
                  <span>HR</span>
                </button>
              </div>
            </div>

            <form className={styles.form} onSubmit={handleCredentialsSubmit}>
              {error && (
                <div className={styles.alertError}>
                  <span>{error}</span>
                  {userNotFound && mode === 'login' && (
                    <button
                      type="button"
                      className={styles.inlineAction}
                      onClick={() => {
                        setMode('signup');
                        setError(null);
                        setUserNotFound(false);
                      }}
                    >
                      Create an account with {email || 'this email'}
                    </button>
                  )}
                </div>
              )}

              {mode === 'signup' && (
                <label className={styles.field}>
                  <span className={styles.fieldLabel}>Full Name</span>
                  <div className={styles.inputWrap}>
                    <User size={16} />
                    <input
                      type="text"
                      required
                      placeholder="Enter your full name"
                      value={fullName}
                      onChange={(e) => setFullName(e.target.value)}
                    />
                  </div>
                </label>
              )}

              <label className={styles.field}>
                <span className={styles.fieldLabel}>Email Address</span>
                <div className={styles.inputWrap}>
                  <Mail size={16} />
                  <input
                    type="email"
                    required
                    placeholder="you@company.com"
                    value={email}
                    onChange={(e) => setEmail(e.target.value)}
                  />
                </div>
              </label>

              <label className={styles.field}>
                <span className={styles.fieldLabel}>Password</span>
                <div className={styles.inputWrap}>
                  <Lock size={16} />
                  <input
                    type="password"
                    required
                    minLength={mode === 'signup' ? 6 : undefined}
                    placeholder={mode === 'signup' ? 'Minimum 6 characters' : 'Enter your password'}
                    value={password}
                    onChange={(e) => setPassword(e.target.value)}
                  />
                </div>
              </label>

              <Button type="submit" className={styles.submitBtn} disabled={submitting}>
                {submitting
                  ? 'Sending OTP...'
                  : mode === 'login'
                    ? `Sign In as ${role} & Send OTP`
                    : `Sign Up as ${role} & Send OTP`}
              </Button>
            </form>
          </>
        )}

        {step === 'otp' && (
          <form className={styles.form} onSubmit={handleVerifyOtp}>
            {infoMessage && <div className={styles.alertInfo}>{infoMessage}</div>}
            {error && <div className={styles.alertError}>{error}</div>}

            <label className={styles.field}>
              <span className={styles.fieldLabel}>6-Digit Gmail OTP</span>
              <div className={styles.inputWrap}>
                <KeyRound size={16} />
                <input
                  type="text"
                  inputMode="numeric"
                  maxLength={6}
                  required
                  autoFocus
                  className={styles.otpInput}
                  placeholder="000000"
                  value={otp}
                  onChange={(e) => setOtp(e.target.value.replace(/\D/g, '').slice(0, 6))}
                />
              </div>
            </label>

            <Button type="submit" className={styles.submitBtn} disabled={submitting}>
              {submitting ? 'Verifying...' : 'Verify OTP & Enter Workspace'}
            </Button>

            <div className={styles.otpActions}>
              <Button
                variant="secondary"
                size="sm"
                onClick={() => {
                  setStep('credentials');
                  setError(null);
                  setInfoMessage(null);
                }}
              >
                <ArrowLeft size={14} />
                <span>Back</span>
              </Button>
              <Button
                variant="secondary"
                size="sm"
                disabled={submitting}
                onClick={() => void handleResendOtp()}
              >
                Resend OTP
              </Button>
            </div>
          </form>
        )}

        
      </div>
    </div>
  );
}
