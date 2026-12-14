// Portable operations for the SSE2 subset used by ooz on scalar WebAssembly.
#pragma once
#include <stdint.h>
#include <string.h>
typedef uint64_t __m64;
union __m128i {
 uint8_t b[16]; uint16_t w[8]; int16_t s[8]; uint32_t d[4]; uint64_t q[2];
};
using V=__m128i;
#define _mm_prefetch(...)
#define _mm_castsi128_ps(x) (x)
#define FOR(i,n) for(int i=0;i<(n);++i)
#define OP(name,member,n,expr) inline V _mm_##name(V a,V b){V r;FOR(i,n)r.member[i]=(expr);return r;}
OP(add_epi8,b,16,a.b[i]+b.b[i])
OP(sub_epi8,b,16,a.b[i]-b.b[i])
OP(add_epi16,w,8,a.w[i]+b.w[i])
OP(sub_epi16,w,8,a.w[i]-b.w[i])
OP(and_si128,q,2,a.q[i]&b.q[i])
OP(xor_si128,q,2,a.q[i]^b.q[i])
OP(cmpeq_epi8,b,16,a.b[i]==b.b[i] ? 255 : 0)
OP(cmpgt_epi16,w,8,a.s[i]>b.s[i] ? 65535 : 0)
OP(max_epu8,b,16,a.b[i]>b.b[i]?a.b[i]:b.b[i])
OP(unpacklo_epi8,w,8,a.b[i]+(b.b[i]<<8))
OP(unpackhi_epi8,w,8,a.b[i+8]+(b.b[i+8]<<8))
OP(unpacklo_epi16,d,4,a.w[i]+((uint32_t)b.w[i]<<16))
inline V _mm_set1_epi8(int x){V a; FOR(i,16)a.b[i]=x;return a;}
inline V _mm_set1_epi16(int x){V a; FOR(i,8)a.w[i]=x;return a;}
inline V _mm_set1_epi32(int x){V a; FOR(i,4)a.d[i]=x;return a;}
inline V _mm_cvtsi32_si128(int x){V a={};a.d[0]=x;return a;}
inline V _mm_set_epi16(short h,short g,short f,short e,short d,short c,short b,short a){short t[]={a,b,c,d,e,f,g,h};V r;FOR(i,8)r.s[i]=t[i];return r;}
inline V _mm_shuffle_epi32(V a,int mask){V r;FOR(i,4)r.d[i]=a.d[(mask>>(2*i))&3];return r;}
inline V _mm_slli_si128(V a,int count){V r={};for(int i=count;i<16;i++)r.b[i]=a.b[i-count];return r;}
inline V _mm_srai_epi16(V a,int count){FOR(i,8)a.s[i]>>=count;return a;}
inline V _mm_srli_epi16(V a,int count){FOR(i,8)a.w[i]>>=count;return a;}
inline int _mm_movemask_epi8(V a){int v=0;FOR(i,16)v|=(a.b[i]>>7)<<i;return v;}
inline V _mm_packs_epi16(V a,V b){V r;FOR(i,16){int x=i<8?a.s[i]:b.s[i-8];r.b[i]=x>127?127:x<-128?-128:x;}return r;}
inline V _mm_loadu_si128(const V*p){V a;__builtin_memcpy(&a,p,16);return a;}
inline V _mm_loadl_epi64(const V*p){V a={};__builtin_memcpy(&a,p,8);return a;}
inline void _mm_storeu_si128(V*p,V a){__builtin_memcpy(p,&a,16);}
inline void _mm_storel_epi64(V*p,V a){__builtin_memcpy(p,&a,8);}
inline void _mm_storeh_pi(__m64*p,V a){__builtin_memcpy(p,&a.q[1],8);}
#undef OP
#undef FOR
