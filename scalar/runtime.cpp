#include <stdint.h>
#include <stdlib.h>
#include <string.h>
#include "ooz.h"
static uint8_t scratch[2097152] __attribute__((aligned(64)));
static uint8_t in[65600], out[65600];
static size_t cursor;
extern "C" {
void* malloc(size_t n){if(n>sizeof(scratch)-cursor)__builtin_trap();void*p=scratch+cursor;cursor+=n;return p;}
void free(void*){}
void* memcpy(void*d,const void*s,size_t n){for(size_t i=0;i<n;++i)((uint8_t*)d)[i]=((const uint8_t*)s)[i];return d;}
void* memmove(void*d,const void*s,size_t n){if(d<s)return memcpy(d,s,n);while(n){--n;((uint8_t*)d)[n]=((const uint8_t*)s)[n];}return d;}
void* memset(void*d,int b,size_t n){for(size_t i=0;i<n;++i)((uint8_t*)d)[i]=b;return d;}
uint8_t* input(){return in;}
uint8_t* output(){return out;}
int decode(unsigned int n,unsigned int m){
 if(n>65536 || m>65536)return -1;
 cursor=0;
 memset(in+n,0,64);
 return Kraken_Decompress(in,n,out,m);
}
}
