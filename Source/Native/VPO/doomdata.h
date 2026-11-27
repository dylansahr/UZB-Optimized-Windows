// Emacs style mode select   -*- C++ -*- 
//-----------------------------------------------------------------------------
//
// Copyright(C) 1993-1996 Id Software, Inc.
// Copyright(C) 2005 Simon Howard
//
// This program is free software; you can redistribute it and/or
// modify it under the terms of the GNU General Public License
// as published by the Free Software Foundation; either version 2
// of the License, or (at your option) any later version.
//
// This program is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU General Public License for more details.
//
// You should have received a copy of the GNU General Public License
// along with this program; if not, write to the Free Software
// Foundation, Inc., 59 Temple Place - Suite 330, Boston, MA
// 02111-1307, USA.
//
// DESCRIPTION:
//  all external data is defined here
//  most of the data is loaded into different structures at run time
//  some internal structures shared by many modules are here
//
//-----------------------------------------------------------------------------

#ifndef __DOOMDATA__
#define __DOOMDATA__

#include "doomtype.h"

#include "doomdef.h"




enum
{
  ML_LABEL,
  ML_THINGS,
  ML_LINEDEFS,
  ML_SIDEDEFS,
  ML_VERTEXES,
  ML_SEGS,
  ML_SSECTORS,
  ML_NODES,
  ML_SECTORS,
  ML_REJECT,
  ML_BLOCKMAP,

  ML_BEHAVIOR
};


typedef struct
{
  short		x;
  short		y;
} PACKEDATTR mapvertex_t;


typedef struct
{
  short		textureoffset;
  short		rowoffset;
  char		toptexture[8];
  char		bottomtexture[8];
  char		midtexture[8];
  short		sector;
} PACKEDATTR mapsidedef_t;



typedef struct
{
  short		v1;
  short		v2;
  short		flags;
  short		special;
  short		tag;
  short		sidenum[2];
} PACKEDATTR maplinedef_t;


typedef struct
{
  short		v1;
  short		v2;
  short		flags;
  unsigned char	special;
  unsigned char args[5];
  short		sidenum[2];
} PACKEDATTR maplinedef_hexen_t;



#define ML_BLOCKING		1

#define ML_BLOCKMONSTERS	2

#define ML_TWOSIDED		4


#define ML_DONTPEGTOP		8

#define ML_DONTPEGBOTTOM	16	

#define ML_SECRET		32

#define ML_SOUNDBLOCK		64

#define ML_DONTDRAW		128

#define ML_MAPPED		256




typedef	struct
{
  short		floorheight;
  short		ceilingheight;
  char		floorpic[8];
  char		ceilingpic[8];
  short		lightlevel;
  short		special;
  short		tag;
} PACKEDATTR mapsector_t;

typedef struct
{
  short		numsegs;
  short		firstseg;	
} PACKEDATTR mapsubsector_t;


typedef struct
{
  short		v1;
  short		v2;
  short		angle;		
  short		linedef;
  short		side;
  short		offset;
} PACKEDATTR mapseg_t;




#define	NF_SUBSECTOR	0x8000

typedef struct
{
  short		x;
  short		y;
  short		dx;
  short		dy;

  short		bbox[2][4];

  unsigned short	children[2];

} PACKEDATTR mapnode_t;




typedef struct
{
    short		x;
    short		y;
    short		angle;
    short		type;
    short		options;
} PACKEDATTR mapthing_t;





#endif
