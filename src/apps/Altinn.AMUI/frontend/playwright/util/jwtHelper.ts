import {
  randomUUID,
  createPrivateKey,
  type KeyObject,
  type JsonWebKey as CryptoJsonWebKey,
} from 'crypto';

import * as jwt from 'jsonwebtoken';

/**
 * JWT Helper Utilities for Maskinporten Integration
 *
 * Provides utilities for creating and signing JWTs used with Maskinporten
 */

/**
 * Generate a unique JWT ID (jti claim)
 * @returns A unique UUID string
 */
export function generateJti(): string {
  return randomUUID();
}

/**
 * Get current timestamps for JWT claims
 * @param expSeconds Expiration time in seconds from now. Default: 60 seconds
 * @returns Object containing iat (issued at) and exp (expires) timestamps
 */
export function getCurrentTimestamps(expSeconds: number = 60): {
  iat: number;
  exp: number;
} {
  const now = Math.floor(Date.now() / 1000);
  return {
    iat: now,
    exp: now + expSeconds,
  };
}

/**
 * Sign a JWT with a JWK private key
 * @param payload The JWT payload (claims)
 * @param privateKey The private key in JWK format
 * @param algorithm The signing algorithm. Default: 'RS256'
 * @returns The signed JWT as a string
 */
export function signJWT(
  payload: Record<string, unknown>,
  privateKey: JsonWebKey,
  algorithm: jwt.Algorithm = 'RS256',
): string {
  // Some tools write an empty `oth` list in ordinary RSA keys. RFC 7518 says to leave it out,
  // and newer Node versions (24.22 in the 24 line, 26.9 in the 26 line) reject the key.
  const { oth, ...keyWithoutOth } = privateKey;

  // Convert JWK to KeyObject for signing
  const keyObject: KeyObject = createPrivateKey({
    key: (oth?.length ? privateKey : keyWithoutOth) as unknown as CryptoJsonWebKey,
    format: 'jwk',
  });

  // Sign the JWT using jsonwebtoken library
  return jwt.sign(payload, keyObject, {
    algorithm,
    keyid: (privateKey as { kid?: string }).kid,
  });
}

/**
 * Create a standard Maskinporten token request JWT
 * @param clientId The Maskinporten client ID
 * @param scope The requested scope
 * @param tokenEndpoint The Maskinporten token endpoint URL
 * @param privateKey The private key in JWK format
 * @param consumerOrg Optional organization number for "behalf of" scenarios
 * @returns The signed JWT as a string
 */
export function createMaskinportenGrantAssertion(
  clientId: string,
  scope: string,
  tokenEndpoint: string,
  privateKey: JsonWebKey,
  consumerOrg?: string,
): string {
  const { iat, exp } = getCurrentTimestamps();
  const jti = generateJti();

  const payload: Record<string, unknown> = {
    aud: tokenEndpoint,
    iss: clientId,
    scope,
    iat,
    exp,
    jti,
  };

  if (consumerOrg) {
    payload.consumer_org = consumerOrg;
  }

  return signJWT(payload, privateKey);
}

/**
 * Create a consent authorization JWT
 * @param clientId The Maskinporten client ID
 * @param consentRequestId The ID of the consent request
 * @param fromPartyUrn The consenting party URN (person or org)
 * @param privateKey The private key in JWK format
 * @param consumerOrg Optional organization number for "behalf of" scenarios
 * @param scope The Maskinporten scope for the consent token. Default: 'altinn:consentrequests.write'
 * @returns The signed JWT as a string
 */
export function createConsentAuthorizationJWT(
  clientId: string,
  consentRequestId: string,
  fromPartyUrn: string,
  privateKey: JsonWebKey,
  consumerOrg?: string,
  scope = 'altinn:consentrequests.write',
): string {
  const { iat, exp } = getCurrentTimestamps();
  const jti = generateJti();

  const payload: Record<string, unknown> = {
    aud: 'https://test.maskinporten.no/', // Default Maskinporten audience
    iss: clientId,
    scope,
    iat,
    exp,
    jti,
    authorization_details: [
      {
        from: fromPartyUrn,
        id: consentRequestId,
        type: 'urn:altinn:consent',
      },
    ],
  };

  if (consumerOrg) {
    payload.consumer_org = consumerOrg;
  }

  return signJWT(payload, privateKey);
}

/**
 * Decode a JWT without verifying signature (useful for debugging)
 * @param token The JWT to decode
 * @returns The decoded payload and header
 */
export function decodeJWT(token: string): { header: object; payload: object } | null {
  return jwt.decode(token, { complete: true }) as { header: object; payload: object } | null;
}
