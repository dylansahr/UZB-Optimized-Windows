
#pragma once

#include <list>

#include "../Backend.h"

class GLRenderDevice;
class GLVertexBuffer;

class GLSharedVertexBuffer
{
public:
	GLSharedVertexBuffer(VertexFormat format, int size) : Format(format), Size(size) { }

	GLuint GetBuffer();
	GLuint GetVAO();

	VertexFormat Format = VertexFormat::Flat;

	int NextPos = 0;
	int Size = 0;

	std::list<GLVertexBuffer*> VertexBuffers;

	static void SetupFlatVAO();
	static void SetupWorldVAO();
	
private:
	GLuint mBuffer = 0;
	GLuint mVAO = 0;
};

class GLVertexBuffer : public VertexBuffer
{
public:
	~GLVertexBuffer();

	void Finalize();

	VertexFormat Format = VertexFormat::Flat;

	GLRenderDevice* Device = nullptr;
	std::list<GLVertexBuffer*>::iterator ListIt;

	int BufferOffset = 0;
	int BufferStartIndex = 0;
	int Size = 0;
};
