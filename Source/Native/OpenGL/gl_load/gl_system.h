#ifndef __GL_PCH_H
#define __GL_PCH_H

#include <math.h>
#include <float.h>
#include <limits.h>
#include <stdlib.h>
#include <stdio.h>
#include <stddef.h>
#include <string.h>
#include <ctype.h>
#include <limits.h>
#include <assert.h>
#include <errno.h>
#include <stdarg.h>
#include <signal.h>
#if !defined(__APPLE__) && !defined(__FreeBSD__) && !defined(__OpenBSD__)
#include <malloc.h>
#endif
#include <time.h>

#include <sys/types.h>
#include <sys/stat.h>
#include <fcntl.h>

#include "OpenGL/gl_load/gl_load.h"

#if defined(__APPLE__)
	#include <OpenGL/OpenGL.h>
#endif



#ifdef _MSC_VER
#pragma warning(disable : 4244)
#pragma warning(disable : 4136)
#pragma warning(disable : 4051)

#pragma warning(disable : 4018)
#pragma warning(disable : 4305)
#endif

#endif
