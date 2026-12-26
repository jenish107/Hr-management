import {
  ArrowLeft,
  CalendarCheck2,
  KeyRound,
  Layers,
  Lock,
  Mail,
  Moon,
  ShieldCheck,
  Sun,
  User,
  Users,
} from 'lucide-react';
import { useState, type SubmitEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import { Button } from '../../components/common/Button';
import { appConfig } from '../../config/appConfig';
import { authService } from '../../features/auth';
import { useAuth } from '../../hooks/useAuth';
import { useTheme } from '../../hooks/useTheme';
import { ApiError } from '../../services/api';
import { isValidEmail } from '../../utils/validators';
import styles from './LoginPage.module.css';

type AuthMode = 'login' | 'signup';
type AuthStep = 'credentials' | 'otp';

const CURRENT_YEAR = new Date().getFullYear();

export function LoginPage() {
  const navigate = useNavigate();
  const { loginSuccess } = useAuth();
  const { theme, toggleTheme } = useTheme();

  const [mode, setMode] = useState<AuthMode>('login');
  const [step, setStep] = useState<AuthStep>('credentials');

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

    if (mode === 'signup' && password.length < 8) {
      setError('Password must be at least 8 characters.');
      return;
    }

    setSubmitting(true);
    try {
      const challenge =
        mode === 'login'
          ? await authService.login({ email: email.trim(), password })
          : await authService.signup({
              fullName: fullName.trim(),
              email: email.trim(),
              password,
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
      const challenge = await authService.resendOtp(email.trim());
      setInfoMessage(challenge.message);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Unable to resend OTP.');
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className={styles.page}>
      {/* Left Enterprise Brand Panel */}
      <aside className={styles.brandPanel} aria-label="Platform overview">
        <div className={styles.brandPanelHeader}>
          <div className={styles.panelLogo} aria-hidden="true">
            <Layers size={21} strokeWidth={2.2} />
          </div>
          <div>
            <div className={styles.panelBrandName}>{appConfig.appName}</div>
            <div className={styles.panelBrandTag}>Enterprise HR Management</div>
          </div>
        </div>

        <div className={styles.panelContent}>
          <h2 className={styles.panelHeading}>
            Modern workforce operations, unified.
          </h2>
          <p className={styles.panelText}>
            Manage employees, departments, attendance, leaves, payroll, and analytics from a
            single secure, role-based workspace.
          </p>

          <div className={styles.featureList}>
            <div className={styles.featureItem}>
              <Users size={18} className={styles.featureIcon} aria-hidden="true" />
              <span>Centralized employee directory &amp; department hierarchy</span>
            </div>
            <div className={styles.featureItem}>
              <CalendarCheck2 size={18} className={styles.featureIcon} aria-hidden="true" />
              <span>GPS-verified attendance, shifts &amp; approval workflows</span>
            </div>
            <div className={styles.featureItem}>
              <ShieldCheck size={18} className={styles.featureIcon} aria-hidden="true" />
              <span>Two-factor Gmail OTP sign-in &amp; granular RBAC security</span>
            </div>
          </div>
        </div>

        <div className={styles.panelFooter}>
          &copy; {CURRENT_YEAR} {appConfig.appName}. Secure enterprise portal.
        </div>
      </aside>

      {/* Right Authentication Area */}
      <div className={styles.authSide}>
        <div className={styles.themeCorner}>
          <Button
            variant="secondary"
            size="sm"
            onClick={toggleTheme}
            aria-label={theme === 'dark' ? 'Switch to light theme' : 'Switch to dark theme'}
          >
            {theme === 'dark' ? <Sun size={15} /> : <Moon size={15} />}
            <span>{theme === 'dark' ? 'Light' : 'Dark'}</span>
          </Button>
        </div>

        <div className={styles.card}>
          <div className={styles.brandRow}>
            <div className={styles.brandMark} aria-hidden="true">
              <Layers size={19} strokeWidth={2.2} />
            </div>
            <div>
              <h1 className={styles.brandTitle}>
                {step === 'otp'
                  ? 'Verify your identity'
                  : mode === 'login'
                    ? 'Welcome back'
                    : 'Create your account'}
              </h1>
              <p className={styles.brandSubtitle}>
                {step === 'otp'
                  ? 'Enter the 6-digit verification code sent to your email'
                  : `Sign in to access your ${appConfig.appName} workspace`}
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

              <form className={styles.form} onSubmit={handleCredentialsSubmit}>
                {error && (
                  <div className={styles.alertError} role="alert">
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
                  <>
                    <div className={styles.alertInfo}>
                      New public accounts are automatically registered as{' '}
                      <strong>Employee</strong>. Elevated roles are assigned by an administrator.
                    </div>
                    <label className={styles.field}>
                      <span className={styles.fieldLabel}>Full Name</span>
                      <div className={styles.inputWrap}>
                        <User size={16} aria-hidden="true" />
                        <input
                          type="text"
                          required
                          autoComplete="name"
                          placeholder="Enter your full name"
                          value={fullName}
                          onChange={(e) => setFullName(e.target.value)}
                        />
                      </div>
                    </label>
                  </>
                )}

                <label className={styles.field}>
                  <span className={styles.fieldLabel}>Email Address</span>
                  <div className={styles.inputWrap}>
                    <Mail size={16} aria-hidden="true" />
                    <input
                      type="email"
                      required
                      autoComplete="email"
                      placeholder="you@company.com"
                      value={email}
                      onChange={(e) => setEmail(e.target.value)}
                    />
                  </div>
                </label>

                <label className={styles.field}>
                  <span className={styles.fieldLabel}>Password</span>
                  <div className={styles.inputWrap}>
                    <Lock size={16} aria-hidden="true" />
                    <input
                      type="password"
                      required
                      autoComplete={mode === 'login' ? 'current-password' : 'new-password'}
                      minLength={mode === 'signup' ? 8 : undefined}
                      placeholder={
                        mode === 'signup' ? 'Minimum 8 characters' : 'Enter your password'
                      }
                      value={password}
                      onChange={(e) => setPassword(e.target.value)}
                    />
                  </div>
                </label>

                <Button
                  type="submit"
                  className={styles.submitBtn}
                  loading={submitting}
                  loadingText="Sending OTP..."
                >
                  {mode === 'login' ? 'Sign In & Send OTP' : 'Create Account & Send OTP'}
                </Button>
              </form>
            </>
          )}

          {step === 'otp' && (
            <form className={styles.form} onSubmit={handleVerifyOtp}>
              {infoMessage && <div className={styles.alertInfo}>{infoMessage}</div>}
              {error && (
                <div className={styles.alertError} role="alert">
                  {error}
                </div>
              )}

              <label className={styles.field}>
                <span className={styles.fieldLabel}>6-Digit Verification Code</span>
                <div className={styles.inputWrap}>
                  <KeyRound size={16} aria-hidden="true" />
                  <input
                    type="text"
                    inputMode="numeric"
                    autoComplete="one-time-code"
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

              <Button
                type="submit"
                className={styles.submitBtn}
                loading={submitting}
                loadingText="Verifying..."
              >
                Verify OTP &amp; Enter Workspace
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
                  <ArrowLeft size={14} aria-hidden="true" />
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
    </div>
  );
}
